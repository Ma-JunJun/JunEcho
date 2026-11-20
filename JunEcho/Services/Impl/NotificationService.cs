using System;
using System.Collections.Generic;
using System.Threading;

using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.Views.Base;

using Microsoft.UI.Dispatching;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 统一通知服务的默认实现：任意线程入队，UI 线程渲染。
    /// 窗口常驻复用（首次显示创建，全部收起后隐藏，进程退出时关闭）。
    /// </summary>
    public sealed class NotificationService : INotificationService
    {
        private readonly DispatcherQueue _dispatcher;
        private readonly IThemeService? _themeService;
        private readonly NotificationQueue _queue;
        private readonly Dictionary<long, NoticeHandle> _handles = new();
        private readonly SilentNoticeLedger _silentLedger = new();

        private NotificationWindow? _window;
        private List<NoticeRect>? _exclusions;
        private DispatcherQueueTimer? _timer;
        private long _nextId;
        private bool _shutdown;

        public NotificationService(DispatcherQueue dispatcher, IThemeService? themeService = null, Func<DateTimeOffset>? clock = null)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _themeService = themeService;
            _queue = new NotificationQueue(clock);

            if (_dispatcher.HasThreadAccess)
            {
                _timer = CreateTimer();
            }
            else
            {
                _dispatcher.TryEnqueue(() => _timer = CreateTimer());
            }
        }

        public event EventHandler<NoticeRequest>? SilentNotified;

        public IReadOnlyList<NoticeRequest> SilentSnapshot => _silentLedger.Snapshot();

        public NoticeHandle Show(NoticeRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var handle = new NoticeHandle(Interlocked.Increment(ref _nextId));
            handle.DismissRequested += (_, _) => Dismiss(handle.Id);

            if (_dispatcher.HasThreadAccess)
            {
                Apply(request, handle);
            }
            else
            {
                _dispatcher.TryEnqueue(() => Apply(request, handle));
            }

            return handle;
        }

        public NoticeHandle Show(NoticeLevel level, string message, string? title = null)
            => Show(new NoticeRequest(level, message, title));

        /// <summary>排除区（DIP），例如超级输入浮窗的当前矩形；浮窗隐藏时由外壳推送空集合。</summary>
        public void SetExclusions(IReadOnlyList<NoticeRect>? exclusions)
        {
            if (!_dispatcher.HasThreadAccess)
            {
                _dispatcher.TryEnqueue(() => SetExclusions(exclusions));
                return;
            }

            _exclusions = exclusions is { Count: > 0 } ? new List<NoticeRect>(exclusions) : null;
            _window?.SetExclusions(_exclusions);
        }

        public void DismissAll()
        {            if (!_dispatcher.HasThreadAccess)
            {
                _dispatcher.TryEnqueue(DismissAll);
                return;
            }

            foreach (var handle in _handles.Values)
            {
                handle.MarkClosed();
            }

            _handles.Clear();
            _queue.DismissAll();
            _window?.Render(Array.Empty<NoticeItem>());
        }

        /// <summary>进程退出时调用：停计时、收起所有条目、关闭窗口。</summary>
        public void Shutdown()
        {
            if (!_dispatcher.HasThreadAccess)
            {
                _dispatcher.TryEnqueue(Shutdown);
                return;
            }

            if (_shutdown)
            {
                return;
            }

            _shutdown = true;
            _timer?.Stop();
            DismissAll();
            _window?.Close();
            _window = null;
        }

        private DispatcherQueueTimer? CreateTimer()
        {
            var timer = _dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(200);
            timer.IsRepeating = true;
            timer.Tick += (_, _) => OnTick();
            timer.Start();
            return timer;
        }

        private void Apply(NoticeRequest request, NoticeHandle handle)
        {
            if (_shutdown)
            {
                handle.MarkClosed();
                return;
            }

            // Error 不允许走静默通道：即使调用方传了 Silent 也强制呈现，避免成为"吞掉错误"的口子。
            if (NoticePolicy.ShouldSilence(request.Level, request.Silent))
            {
                _silentLedger.Add(request);
                SilentNotified?.Invoke(this, request);
                handle.MarkClosed();
                return;
            }

            var item = _queue.Enqueue(request, handle.Id);
            if (item.Id != handle.Id)
            {
                // 命中去重并入了已有条目：本条请求没有独立可见项，句柄立即关闭。
                handle.MarkClosed();
            }
            else
            {
                _handles[item.Id] = handle;
            }

            Render();
        }

        private void Dismiss(long id)
        {
            if (!_dispatcher.HasThreadAccess)
            {
                _dispatcher.TryEnqueue(() => Dismiss(id));
                return;
            }

            if (_handles.Remove(id, out var handle))
            {
                handle.MarkClosed();
            }

            if (_queue.Dismiss(id))
            {
                Render();
            }
        }

        private void OnTick()
        {
            if (_shutdown)
            {
                return;
            }

            var before = new List<long>(_queue.Items.Count);
            foreach (var item in _queue.Items)
            {
                before.Add(item.Id);
            }

            if (!_queue.Expire())
            {
                return;
            }

            foreach (var id in before)
            {
                if (_handles.Remove(id, out var handle))
                {
                    handle.MarkClosed();
                }
            }

            Render();
        }

        private void Render()
        {
            if (_shutdown)
            {
                return;
            }

            _window ??= new NotificationWindow(Dismiss, Pause, _themeService);
            if (_exclusions is not null)
            {
                _window.SetExclusions(_exclusions);
            }

            _window.Render(new List<NoticeItem>(_queue.Items));
        }

        private void Pause(bool paused)
        {
            if (!_dispatcher.HasThreadAccess)
            {
                _dispatcher.TryEnqueue(() => Pause(paused));
                return;
            }

            _queue.SetPaused(paused);
        }
    }
}
