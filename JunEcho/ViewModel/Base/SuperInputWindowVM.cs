using CommunityToolkit.Mvvm.ComponentModel;

using JunEcho.Services;

using Microsoft.UI.Dispatching;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;

namespace JunEcho.ViewModel.Base
{
    /// <summary>浮窗候选条目：正文、来源与命中下标（高亮由窗口按 MatchedIndices 渲染）。</summary>
    public sealed record SuperInputCandidate(
        string Text,
        string? SourceName,
        ScriptMatchKind MatchKind,
        IReadOnlyList<int> MatchedIndices);

    /// <summary>
    /// 超级输入浮窗自己的 ViewModel：只负责查询文本、候选集合与提交，
    /// 窗口定位、上屏与焦点由 <c>SuperInputWindow</c> 负责。
    /// </summary>
    public sealed partial class SuperInputWindowVM : ObservableObject, IDisposable
    {
        private const int DebounceMilliseconds = 100;

        private readonly IScriptSearchService _search;
        private readonly CommonModel.Settings.IAppSettingsService _settings;

        private CancellationTokenSource? _pendingCts;
        private int _searchVersion;
        private bool _compositionActive;
        private long _compositionStartedAt;
        private bool _warmedUp;
        private bool _disposed;

        private readonly DispatcherQueue? _dispatcher;
        private int _refreshQueued;
        private bool _isPresented;
        private bool _pendingRefresh;

        [ObservableProperty]
        private string query = string.Empty;

        /// <summary>当前候选（已按检索侧的排序原样渲染）。</summary>
        public ObservableCollection<SuperInputCandidate> Candidates { get; } = new();

        /// <summary>用户确认某条候选，参数是要上屏的文本。</summary>
        public event Action<string>? CommitRequested;

        /// <summary>候选集合变化，窗口据此调整自身高度。</summary>
        public event Action? CandidatesChanged;

        public SuperInputWindowVM(IScriptSearchService search, CommonModel.Settings.IAppSettingsService settings)
        {
            _search = search;
            _settings = settings;
            _dispatcher = DispatcherQueue.GetForCurrentThread();
            _search.Changed += OnSearchSourceChanged;
        }

        /// <summary>
        /// 索引失效后的回调：可能来自后台线程，先合并、再切回 UI 线程，绝不在这里改集合。
        /// </summary>
        private void OnSearchSourceChanged(object? sender, EventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            // 同一批数据变动只排一次刷新；排队期间再来的触发直接丢弃。
            if (Interlocked.Exchange(ref _refreshQueued, 1) == 1)
            {
                return;
            }

            var dispatcher = _dispatcher;
            if (dispatcher is null)
            {
                Interlocked.Exchange(ref _refreshQueued, 0);
                return;
            }

            var enqueued = dispatcher.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                Interlocked.Exchange(ref _refreshQueued, 0);
                QueueRefresh();
            });

            if (!enqueued)
            {
                Interlocked.Exchange(ref _refreshQueued, 0);
            }
        }

        /// <summary>按输入框当前文本重查一次；隐藏期间只记标记，重新显示时再查。</summary>
        private void QueueRefresh()
        {
            if (_disposed)
            {
                return;
            }

            if (!_isPresented)
            {
                _pendingRefresh = true;
                return;
            }

            // 复用输入路径：内部会递增版本、取消上一次请求，旧结果不会覆盖新结果。
            _ = SearchAfterDebounceAsync(Query);
        }

        /// <summary>窗口显示/隐藏时调用：隐藏期间不查询，重新显示时补一次待处理的刷新。</summary>
        public void SetPresented(bool presented)
        {
            _isPresented = presented;
            if (presented && _pendingRefresh)
            {
                _pendingRefresh = false;
                QueueRefresh();
            }
        }

        /// <summary>浮窗打开时预热一次索引，避免首键卡顿。</summary>
        public void Warmup()
        {
            if (_warmedUp || _disposed)
            {
                return;
            }

            _warmedUp = true;
            _ = WarmupAsync();
        }

        private async Task WarmupAsync()
        {
            try
            {
                await _search.WarmupAsync().ConfigureAwait(false);
            }
            catch
            {
            }
        }

        partial void OnQueryChanged(string value) => _ = SearchAfterDebounceAsync(value);

        /// <summary>输入法组字期间不检索；组字结束后用当前文本补一次。</summary>
        public void SetCompositionActive(bool active)
        {
            _compositionActive = active;
            if (active)
            {
                _compositionStartedAt = Environment.TickCount64;
                return;
            }

            if (!_disposed)
            {
                _ = SearchAfterDebounceAsync(Query);
            }
        }

        /// <summary>
        /// 组字中判定带自愈：只信任 2 秒内的组字标记。
        /// WinUI 的 TextCompositionEnded 在部分输入法提交路径上不触发，若只信标记会永久停止检索。
        /// </summary>
        private bool IsComposing()
        {
            if (!_compositionActive)
            {
                return false;
            }

            if (Environment.TickCount64 - _compositionStartedAt < 2000)
            {
                return true;
            }

            _compositionActive = false;
            return false;
        }

        /// <summary>WinUI 3 没有可靠的 UI 同步上下文，结果一律显式切回 UI 线程再改集合。</summary>
        private void RunOnUiThread(Action action)
        {
            var dispatcher = _dispatcher;
            if (dispatcher is null || dispatcher.HasThreadAccess)
            {
                action();
                return;
            }

            dispatcher.TryEnqueue(DispatcherQueuePriority.Normal, () => action());
        }

        private async Task SearchAfterDebounceAsync(string? value)
        {
            if (_disposed)
            {
                return;
            }

            var version = ++_searchVersion;
            var cts = new CancellationTokenSource();
            var previous = _pendingCts;
            _pendingCts = cts;
            previous?.Cancel();
            previous?.Dispose();

            var keyword = value?.Trim() ?? string.Empty;

            // 每次输入先清空旧候选：空输入不查，非空也先清掉上一次的结果再等去抖。
            RunOnUiThread(() =>
            {
                if (!_disposed && version == _searchVersion)
                {
                    ReplaceCandidates(Array.Empty<SuperInputCandidate>());
                }
            });

            if (keyword.Length == 0)
            {
                return;
            }

            try
            {
                await Task.Delay(DebounceMilliseconds, cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            // 组字中不查：等组字结束事件再补一次。
            if (_disposed || version != _searchVersion || IsComposing())
            {
                return;
            }

            ScriptSearchResult result;
            try
            {
                // 取消只用于停止等待，不参与匹配判定。
                result = await _search.QueryAsync(keyword, _settings.SuperInputMaxCandidates, cts.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                return;
            }

            if (_disposed || version != _searchVersion)
            {
                return;
            }

            // 回显与当前输入不一致说明结果已过期，直接丢弃，不覆盖新结果。
            if (!string.Equals(result.Query, keyword, StringComparison.Ordinal))
            {
                return;
            }

            var items = new List<SuperInputCandidate>(result.Hits.Count);
            foreach (var hit in result.Hits)
            {
                items.Add(new SuperInputCandidate(hit.Text, hit.PageName, hit.MatchKind, hit.MatchedIndices));
            }

            RunOnUiThread(() =>
            {
                if (!_disposed && version == _searchVersion)
                {
                    ReplaceCandidates(items);
                }
            });
        }

        /// <summary>提交一条候选（上屏由窗口执行）。</summary>
        public void Commit(SuperInputCandidate? candidate)
        {
            if (candidate is null || string.IsNullOrEmpty(candidate.Text))
            {
                return;
            }

            CommitRequested?.Invoke(candidate.Text);
        }

        /// <summary>清空输入与候选（仅在上屏成功后调用）。</summary>
        public void Reset()
        {
            _searchVersion++;
            _pendingCts?.Cancel();
            Query = string.Empty;
            ReplaceCandidates(Array.Empty<SuperInputCandidate>());
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _searchVersion++;
            _pendingCts?.Cancel();
            _pendingCts?.Dispose();
            _pendingCts = null;

            // 退订检索源，避免窗口销毁后仍被回调持有。
            _search.Changed -= OnSearchSourceChanged;
        }

        private void ReplaceCandidates(IReadOnlyList<SuperInputCandidate> items)
        {
            Candidates.Clear();
            foreach (var item in items)
            {
                Candidates.Add(item);
            }

            CandidatesChanged?.Invoke();
        }
    }
}
