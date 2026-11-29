using System;
using System.Collections.Generic;
using System.Threading;

using JunEcho.Localization;
using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.Threading;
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
        private readonly ILocalizationService _localization;
        private readonly NotificationQueue _queue;
        private readonly Dictionary<long, NoticeHandle> _handles = new();
        private readonly SilentNoticeLedger _silentLedger = new();

        private NotificationWindow? _window;
        private List<NoticeRect>? _exclusions;
        private DispatcherQueueTimer? _timer;
        private long _nextId;
        private bool _shutdown;

        public NotificationService(DispatcherQueue dispatcher, ILocalizationService localization, IThemeService? themeService = null, Func<DateTimeOffset>? clock = null)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
            _themeService = themeService;
            _queue = new NotificationQueue(clock);

            UiThread.TryInvoke(_dispatcher, () => _timer = CreateTimer());
        }

        public event EventHandler<NoticeRequest>? SilentNotified;

        public IReadOnlyList<NoticeRequest> SilentSnapshot => _silentLedger.Snapshot();

        public NoticeHandle Show(NoticeRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var handle = new NoticeHandle(Interlocked.Increment(ref _nextId));
            handle.DismissRequested += (_, _) => Dismiss(handle.Id);

            UiThread.TryInvoke(_dispatcher, () => Apply(request, handle));

            return handle;
        }

        public NoticeHandle Show(NoticeLevel level, string message, string? title = null)
            => Show(new NoticeRequest(level, message, title));

        /// <summary>排除区（DIP），例如超级输入浮窗的当前矩形；浮窗隐藏时由外壳推送空集合。</summary>
        public void SetExclusions(IReadOnlyList<NoticeRect>? exclusions)
        {
            UiThread.TryInvoke(_dispatcher, () =>
            {
                if (_shutdown)
                {
                    return;
                }

                _exclusions = exclusions is { Count: > 0 } ? new List<NoticeRect>(exclusions) : null;
                _window?.SetExclusions(_exclusions);
            });
        }

        public void DismissAll()
        {
            UiThread.TryInvoke(_dispatcher, () =>
            {
                foreach (var handle in _handles.Values)
                {
                    handle.MarkClosed();
                }

                _handles.Clear();
                _queue.DismissAll();
                _window?.Render(Array.Empty<NoticeItem>());
            });
        }

        /// <summary>进程退出时调用：停计时、收起所有条目、关闭窗口并解绑事件。</summary>
        public void Shutdown()
        {
            UiThread.TryInvoke(_dispatcher, () =>
            {
                if (_shutdown)
                {
                    return;
                }

                _shutdown = true;

                if (_timer is not null)
                {
                    _timer.Stop();
                    _timer.Tick -= OnTimerTick;
                    _timer = null;
                }

                // 释放外部订阅，避免服务退出后仍被持有。
                SilentNotified = null;

                DismissAll();

                // 先摘掉字段再关窗：Close 触发的回调里不会再读到旧窗口。
                var window = _window;
                _window = null;
                window?.Close();
            });
        }

        private void OnTimerTick(DispatcherQueueTimer sender, object args) => OnTick();

        private DispatcherQueueTimer? CreateTimer()
        {
            var timer = _dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(200);
            timer.IsRepeating = true;
            timer.Tick += OnTimerTick;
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
            if (NoticePolicy.Route(request) == NoticeRoute.Silent)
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
            UiThread.TryInvoke(_dispatcher, () =>
            {
                if (_handles.Remove(id, out var handle))
                {
                    handle.MarkClosed();
                }

                if (_queue.Dismiss(id))
                {
                    Render();
                }
            });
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

            _window ??= new NotificationWindow(Dismiss, Pause, _themeService, _localization);
            if (_exclusions is not null)
            {
                _window.SetExclusions(_exclusions);
            }

            _window.Render(new List<NoticeItem>(_queue.Items));
        }

        private void Pause(bool paused) => UiThread.TryInvoke(_dispatcher, () => _queue.SetPaused(paused));
    }
}
