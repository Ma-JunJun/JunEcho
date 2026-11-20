using JunEcho.Services;

using SqlClient;
using SqlClient.Entity;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 话术检索实现：一次性把可见脚本页下的话术装入内存索引，
    /// 逐键检索只在内存做匹配，不产生按输入触发的 SQL 查询。
    /// </summary>
    internal sealed class ScriptSearchService : IScriptSearchService
    {
        /// <summary>父链解析的深度上限，防止脏数据成环导致死循环。</summary>
        private const int MaxPageDepth = 64;

        /// <summary>同一批写操作的合并窗口：期间多次失效只发一次 Changed。</summary>
        private static readonly TimeSpan ChangedCoalesceDelay = TimeSpan.FromMilliseconds(120);

        /// <summary>优先队列比较器：值越小越"差"，堆顶即最该被淘汰的候选（更长、ID 更大）。</summary>
        private static readonly IComparer<Candidate> WorstFirst = Comparer<Candidate>.Create((a, b) =>
        {
            var byLength = b.Text.Length.CompareTo(a.Text.Length);
            return byLength != 0 ? byLength : string.CompareOrdinal(b.ChatId, a.ChatId);
        });

        /// <summary>输出排序：短文本优先，其次按 ID 稳定排序。</summary>
        private static readonly IComparer<Candidate> BestFirst = Comparer<Candidate>.Create((a, b) =>
        {
            var byLength = a.Text.Length.CompareTo(b.Text.Length);
            return byLength != 0 ? byLength : string.CompareOrdinal(a.ChatId, b.ChatId);
        });

        private readonly SqliteHelper _sql;
        private readonly object _rebuildLock = new();

        private IReadOnlyList<Entry> _entries = Array.Empty<Entry>();
        private int _builtVersion = -1;
        private DateTime _builtFileTimeUtc;
        private Task? _rebuildTask;
        private int _changedPending;

        private sealed record Entry(string ChatId, string Text, string? PageId, string? PageName);

        private sealed record Candidate(
            string ChatId,
            string Text,
            string? PageId,
            string? PageName,
            ScriptMatchKind Kind,
            int MatchStart);

        public ScriptSearchService(SqliteHelper sql)
        {
            _sql = sql;
            ScriptSearchVersion.Subscribe(this);
        }

        public event EventHandler? Changed;

        public void Invalidate() => ScriptSearchVersion.Bump();

        /// <summary>
        /// 索引已失效后的通知入口：合并短时间内的多次失效，延迟到后台线程触发一次 Changed。
        /// 由版本号变更（写操作）与查询时的文件时间检测共同调用。
        /// </summary>
        internal void NotifyInvalidated()
        {
            if (Interlocked.Exchange(ref _changedPending, 1) == 1)
                return;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(ChangedCoalesceDelay).ConfigureAwait(false);
                    Interlocked.Exchange(ref _changedPending, 0);
                    RaiseChanged();
                }
                catch
                {
                    // 后台调度失败也不能影响写操作或查询。
                    Interlocked.Exchange(ref _changedPending, 0);
                }
            });
        }

        private void RaiseChanged()
        {
            var handlers = Changed;
            if (handlers is null)
                return;

            // 逐个调用并吞掉订阅方异常：通知不能把写操作或查询带崩。
            foreach (EventHandler handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(this, EventArgs.Empty);
                }
                catch
                {
                    // ignored
                }
            }
        }

        public Task WarmupAsync(CancellationToken cancellationToken = default)
            => GetEntriesAsync(cancellationToken);

        public async ValueTask<ScriptSearchResult> QueryAsync(
            string? query,
            int limit = 5,
            CancellationToken cancellationToken = default)
        {
            var keyword = query?.Trim();
            if (string.IsNullOrEmpty(keyword))
                return new ScriptSearchResult(keyword ?? string.Empty, Array.Empty<ScriptSearchHit>(), false);

            var take = Math.Clamp(limit, 1, 50);
            var entries = await GetEntriesAsync(cancellationToken).ConfigureAwait(false);

            // 两个档位各自维护容量为 take 的有界堆：内存与耗时都不随命中总量线性增长。
            var contiguous = new PriorityQueue<Candidate, Candidate>(WorstFirst);
            var scattered = new PriorityQueue<Candidate, Candidate>(WorstFirst);
            var contiguousTotal = 0;
            var scatteredTotal = 0;

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var start = entry.Text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
                if (start >= 0)
                {
                    contiguousTotal++;
                    Offer(contiguous, new Candidate(entry.ChatId, entry.Text, entry.PageId, entry.PageName, ScriptMatchKind.Contiguous, start), take);
                }
                else if (IsScatteredMatch(entry.Text, keyword))
                {
                    scatteredTotal++;
                    Offer(scattered, new Candidate(entry.ChatId, entry.Text, entry.PageId, entry.PageName, ScriptMatchKind.Scattered, -1), take);
                }
            }

            var hits = new List<ScriptSearchHit>(take);
            foreach (var hit in DrainSorted(contiguous, keyword))
            {
                if (hits.Count >= take) break;
                hits.Add(hit);
            }

            if (hits.Count < take)
            {
                foreach (var hit in DrainSorted(scattered, keyword))
                {
                    if (hits.Count >= take) break;
                    hits.Add(hit);
                }
            }

            var hasMore = contiguousTotal + scatteredTotal > hits.Count;
            return new ScriptSearchResult(keyword, hits, hasMore);
        }

        public async Task<IReadOnlyList<ScriptSearchHit>> SearchAsync(
            string? query,
            int limit = 5,
            CancellationToken cancellationToken = default)
        {
            var result = await QueryAsync(query, limit, cancellationToken).ConfigureAwait(false);
            return result.Hits;
        }

        /// <summary>把候选放进有界堆；满员时只有比堆顶（最差者）更好的候选才替换。</summary>
        private static void Offer(PriorityQueue<Candidate, Candidate> heap, Candidate candidate, int capacity)
        {
            if (heap.Count < capacity)
            {
                heap.Enqueue(candidate, candidate);
                return;
            }

            heap.TryPeek(out var worst, out _);
            if (worst is not null && WorstFirst.Compare(candidate, worst) > 0)
            {
                heap.Dequeue();
                heap.Enqueue(candidate, candidate);
            }
        }

        private static List<ScriptSearchHit> DrainSorted(
            PriorityQueue<Candidate, Candidate> heap,
            string keyword)
        {
            var candidates = new List<Candidate>(heap.Count);
            while (heap.TryDequeue(out var candidate, out _))
                candidates.Add(candidate);

            candidates.Sort(BestFirst);

            var hits = new List<ScriptSearchHit>(candidates.Count);
            foreach (var candidate in candidates)
            {
                hits.Add(new ScriptSearchHit(
                    candidate.ChatId,
                    candidate.Text,
                    candidate.PageId,
                    candidate.PageName,
                    candidate.Kind,
                    BuildMatchedIndices(candidate, keyword)));
            }

            return hits;
        }

        private static IReadOnlyList<int> BuildMatchedIndices(Candidate candidate, string keyword)
        {
            if (candidate.Kind == ScriptMatchKind.Contiguous)
            {
                var indices = new int[keyword.Length];
                for (var i = 0; i < indices.Length; i++)
                    indices[i] = candidate.MatchStart + i;
                return indices;
            }

            var scattered = new List<int>(keyword.Length);
            var matched = 0;
            for (var i = 0; i < candidate.Text.Length && matched < keyword.Length; i++)
            {
                if (char.ToUpperInvariant(candidate.Text[i]) == char.ToUpperInvariant(keyword[matched]))
                {
                    scattered.Add(i);
                    matched++;
                }
            }

            return scattered;
        }

        /// <summary>分散命中：关键词的字符按顺序出现在话术中（不要求相邻）。</summary>
        private static bool IsScatteredMatch(string text, string keyword)
        {
            var matched = 0;
            foreach (var ch in text)
            {
                if (char.ToUpperInvariant(ch) == char.ToUpperInvariant(keyword[matched]))
                {
                    matched++;
                    if (matched == keyword.Length) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 取索引快照。重建作为独立任务运行，不跟随调用方的取消令牌：
        /// 调用方取消只是不再等待，重建仍会跑完。
        /// </summary>
        private async Task<IReadOnlyList<Entry>> GetEntriesAsync(CancellationToken cancellationToken)
        {
            if (!IsStale())
                return _entries;

            // 查询时才发现的数据文件变化（外部写入/第二个实例）同样算失效并通知。
            NotifyInvalidated();

            Task rebuild;
            lock (_rebuildLock)
            {
                if (!IsStale())
                    return _entries;

                _rebuildTask ??= Task.Run(RebuildIndex);
                rebuild = _rebuildTask;
            }

            await rebuild.WaitAsync(cancellationToken).ConfigureAwait(false);
            return _entries;
        }

        private void RebuildIndex()
        {
            try
            {
                // 版本与文件时间都在查询前采样：期间若有写入，下次检索会再次失效。
                var version = ScriptSearchVersion.Current;
                var fileTime = GetDatabaseWriteTimeUtc();

                var titles = _sql.GetAllScriptTitles();
                var chats = _sql.GetAllChats();

                _entries = BuildEntries(titles, chats);
                _builtFileTimeUtc = fileTime;
                Volatile.Write(ref _builtVersion, version);
            }
            finally
            {
                lock (_rebuildLock)
                {
                    _rebuildTask = null;
                }
            }
        }

        /// <summary>索引是否失效：进程内写入版本变化，或数据库文件时间变化（外部写入/第二个实例）。</summary>
        private bool IsStale()
        {
            if (Volatile.Read(ref _builtVersion) != ScriptSearchVersion.Current)
                return true;
            return _builtFileTimeUtc != GetDatabaseWriteTimeUtc();
        }

        private DateTime GetDatabaseWriteTimeUtc()
        {
            try
            {
                return File.GetLastWriteTimeUtc(_sql.DatabasePath);
            }
            catch (IOException)
            {
                return DateTime.MinValue;
            }
            catch (UnauthorizedAccessException)
            {
                return DateTime.MinValue;
            }
        }

        private static IReadOnlyList<Entry> BuildEntries(
            IReadOnlyList<ScriptTitle> titles,
            IReadOnlyList<Chat> chats)
        {
            var titleById = new Dictionary<string, ScriptTitle>(StringComparer.Ordinal);
            foreach (var title in titles)
                titleById[title.PId] = title;

            var parentByChatId = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var chat in chats)
            {
                if (!string.IsNullOrEmpty(chat.CId))
                    parentByChatId[chat.CId] = chat.CParent;
            }

            var entries = new List<Entry>(chats.Count);
            foreach (var chat in chats)
            {
                if (string.IsNullOrWhiteSpace(chat.CContent))
                    continue;

                // c_parent 可能指向脚本页，也可能指向父话术；向上回溯到脚本页。
                var pageId = ResolvePageId(chat.CParent, titleById, parentByChatId);
                if (pageId is null)
                    continue;

                var title = titleById[pageId];
                if (title.PShow == 0 || (title.PDel ?? 0) != 0)
                    continue;

                entries.Add(new Entry(chat.CId, chat.CContent, pageId, title.PDisplayName));
            }

            return entries;
        }

        private static string? ResolvePageId(
            string parentId,
            Dictionary<string, ScriptTitle> titleById,
            Dictionary<string, string> parentByChatId)
        {
            var current = parentId;
            for (var depth = 0; depth < MaxPageDepth; depth++)
            {
                if (string.IsNullOrEmpty(current))
                    return null;
                if (titleById.ContainsKey(current))
                    return current;
                if (!parentByChatId.TryGetValue(current, out var next))
                    return null;
                current = next;
            }

            return null;
        }
    }

    /// <summary>话术库写入版本号：写入方自增，检索方据此判断是否重建索引，并向已订阅实例转发变更通知。</summary>
    internal static class ScriptSearchVersion
    {
        private static readonly object _listenerGate = new();
        private static readonly List<WeakReference<ScriptSearchService>> _listeners = new();
        private static int _value;

        public static int Current => Volatile.Read(ref _value);

        /// <summary>服务实例在构造时登记；弱引用，实例被回收后不阻止其释放。</summary>
        public static void Subscribe(ScriptSearchService service)
        {
            lock (_listenerGate)
            {
                Cleanup();
                _listeners.Add(new WeakReference<ScriptSearchService>(service));
            }
        }

        /// <summary>版本号自增即"标记失效"，随后通知订阅实例（实例侧自行合并与后台触发）。</summary>
        public static void Bump()
        {
            Interlocked.Increment(ref _value);

            List<ScriptSearchService> targets;
            lock (_listenerGate)
            {
                Cleanup();
                targets = new List<ScriptSearchService>(_listeners.Count);
                foreach (var reference in _listeners)
                {
                    if (reference.TryGetTarget(out var target))
                        targets.Add(target);
                }
            }

            foreach (var target in targets)
            {
                try
                {
                    target.NotifyInvalidated();
                }
                catch
                {
                    // 订阅方异常不得影响写操作。
                }
            }
        }

        private static void Cleanup()
        {
            for (var i = _listeners.Count - 1; i >= 0; i--)
            {
                if (!_listeners[i].TryGetTarget(out _))
                    _listeners.RemoveAt(i);
            }
        }
    }
}
