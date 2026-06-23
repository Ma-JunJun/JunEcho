using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using Win32Library.Common.Core;
using Win32Library.Window;
using Win32Library.WindowTools;

using Windows.Foundation;

using WinUIEx;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 管理窗口吸附逻辑：监听输入焦点窗口变化，自动调整窗口位置跟随目标。
    /// 所有吸附相关的 InputWatcher / RectWatcher 生命周期、定位计算集中于此。
    /// </summary>
    public sealed class WindowAdsorptionService : IDisposable
    {
        private readonly Window _window;
        private readonly AppWindow _appWindow;
        private readonly DispatcherQueue _dispatcher;

        private InputWindowWatcher? _inputWatcher;
        private WindowRectWatcher? _rectWatcher;
        private WindowRECT _desktopRect;
        private WindowRECT _windowRect;
        private bool _disposed;

        public bool IsActive { get; private set; }

        /// <summary>吸附的窗口矩形（由外部 SizeChanged 更新）</summary>
        public WindowRECT WindowRect => _windowRect;

        /// <summary>当吸附过程中需要改变窗口可见性时触发。true 表示显示，false 表示隐藏。</summary>
        public event Action<bool>? VisibilityChanged;

        /// <summary>白名单：标题/进程名包含任一模式即允许吸附。为空时不过滤。</summary>
        public HashSet<string> Whitelist { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>黑名单：标题/进程名包含任一模式即排除。默认排除 Explorer/系统/Visual/Debug。</summary>
        public HashSet<string> Blacklist { get; } = new(StringComparer.OrdinalIgnoreCase)
        {
            "Explorer.EXE", "系统", "Visual", "Debug"
        };

        public WindowAdsorptionService(Window window, AppWindow appWindow)
        {
            _window = window;
            _appWindow = appWindow;
            _dispatcher = window.DispatcherQueue;
            _desktopRect = WindowHelper.GetWindowRECT(WindowHelper.GetDesktopWindowHandle());
            _windowRect = WindowHelper.GetWindowRECT(window.GetWindowHandle());
        }

        /// <summary>启动吸附：开始监听输入焦点窗口</summary>
        public void Start()
        {
            StopInternal();

            _inputWatcher = new InputWindowWatcher();
            _inputWatcher.OnTextInputEnter += OnTextInputEnter;
            _inputWatcher.OnWindowLeave += OnTextInputLeave;

            // 将配置好的白/黑名单同步到 InputWatcher
            foreach (var item in Whitelist)
                _inputWatcher.Whitelist.Add(item);
            foreach (var item in Blacklist)
                _inputWatcher.Blacklist.Add(item);

            _inputWatcher.Start();

            IsActive = true;
        }

        /// <summary>停止吸附：注销所有监听</summary>
        public void Stop()
        {
            StopInternal();
            IsActive = false;
        }

        /// <summary>由外部通知窗口矩形已变更（通常在 SizeChanged 中调用）</summary>
        public void UpdateWindowRect()
        {
            _windowRect = WindowHelper.GetWindowRECT(_window.GetWindowHandle());
        }

        private void StopInternal()
        {
            // 先摘掉引用，不阻塞调用线程
            var oldInput = Interlocked.Exchange(ref _inputWatcher, null);
            var oldRect = Interlocked.Exchange(ref _rectWatcher, null);

            if (oldInput != null || oldRect != null)
            {
                _ = Task.Run(() =>
                {
                    if (oldInput != null)
                    {
                        oldInput.OnTextInputEnter -= OnTextInputEnter;
                        oldInput.OnWindowLeave -= OnTextInputLeave;
                        oldInput.Dispose();
                    }

                    if (oldRect != null)
                    {
                        UnsubscribeRectWatcherInstance(oldRect);
                        oldRect.Dispose();
                    }
                });
            }
        }

        #region InputWatcher 事件

        private void OnTextInputLeave(nint caretHwnd, nint rootHwnd)
        {
            var oldRect = Interlocked.Exchange(ref _rectWatcher, null);
            if (oldRect != null)
            {
                _ = Task.Run(() =>
                {
                    UnsubscribeRectWatcherInstance(oldRect);
                    oldRect.Stop();
                    oldRect.Dispose();
                });
            }
        }

        private void OnTextInputEnter(nint caretHwnd, nint rootHwnd, WindowPoint point, WindowRECT targetRect)
        {
            // 先创建新的 RectWatcher，不阻塞等旧的清理完
            var oldRect = Interlocked.Exchange(ref _rectWatcher, null);

            _rectWatcher = new WindowRectWatcher(rootHwnd);
            SubscribeRectWatcher();
            _rectWatcher.Start();

            _dispatcher.TryEnqueue(() =>
            {
                if (!_appWindow.IsVisible)
                {
                    VisibilityChanged?.Invoke(true);
                }
                Debug.WriteLine("识别到输入焦点！");
                RepositionRelativeToTarget(targetRect);
            });

            // 异步清理旧的 RectWatcher
            if (oldRect != null)
            {
                _ = Task.Run(() =>
                {
                    UnsubscribeRectWatcherInstance(oldRect);
                    oldRect.Stop();
                    oldRect.Dispose();
                });
            }
        }

        #endregion

        #region RectWatcher 事件

        private void OnTargetNormalized(nint hwnd, WindowRECT target)
        {
            _dispatcher.TryEnqueue(() =>
            {
                VisibilityChanged?.Invoke(true);
                RepositionRelativeToTarget(target);
            });
        }

        private void OnTargetRestored(nint hwnd, WindowRECT target)
        {
            _dispatcher.TryEnqueue(() =>
            {
                VisibilityChanged?.Invoke(true);
                RepositionRelativeToTarget(target);
            });
        }

        private void OnTargetMaximized(nint hwnd, WindowRECT target)
        {
            Debug.WriteLine("窗口被最大化");
            _dispatcher.TryEnqueue(() => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetMinimized(nint hwnd, WindowRECT target)
        {
            _dispatcher.TryEnqueue(() => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetClosed(nint hwnd)
        {
            _dispatcher.TryEnqueue(() => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetMoved(nint hwnd, WindowRECT target)
        {
            _dispatcher.TryEnqueue(() =>
            {
                if ((target.Right + _windowRect.Width) > _desktopRect.Right)
                {
                    _appWindow.Move(new(target.Left - _windowRect.Width, target.Top));
                }
                else
                {
                    _appWindow.Move(new(target.Right, target.Top));
                }
            });
        }

        private void OnTargetResized(nint hwnd, WindowRECT target)
        {
            _dispatcher.TryEnqueue(() =>
            {
                _appWindow.Resize(new(_windowRect.Width, target.Height));
                if ((target.Right + _windowRect.Width) > _desktopRect.Right)
                {
                    _appWindow.Move(new(target.Left + _windowRect.Width, target.Top));
                }
                else
                {
                    _appWindow.Move(new(target.Right, target.Top));
                }
            });
        }

        #endregion

        #region 定位计算

        /// <summary>
        /// 根据桌面空间，将窗口放到目标右侧或左侧，并匹配目标高度。
        /// </summary>
        private void RepositionRelativeToTarget(WindowRECT target)
        {
            if ((target.Right + _windowRect.Width) > _desktopRect.Right)
            {
                _window.Move(target.Left - _windowRect.Width, target.Top);
            }
            else
            {
                _window.Move(target.Right, target.Top);
            }
            _appWindow.Resize(new(_windowRect.Width, target.Height));
        }

        #endregion

        #region Subscription helpers

        private void SubscribeRectWatcher()
        {
            if (_rectWatcher is null) return;
            _rectWatcher.OnWindowResized += OnTargetResized;
            _rectWatcher.OnWindowMoved += OnTargetMoved;
            _rectWatcher.OnWindowClosed += OnTargetClosed;
            _rectWatcher.OnWindowMinimized += OnTargetMinimized;
            _rectWatcher.OnWindowMaximized += OnTargetMaximized;
            _rectWatcher.OnWindowRestored += OnTargetRestored;
            _rectWatcher.OnWindowNormalized += OnTargetNormalized;
        }

        private void UnsubscribeRectWatcherInstance(WindowRectWatcher watcher)
        {
            watcher.OnWindowResized -= OnTargetResized;
            watcher.OnWindowMoved -= OnTargetMoved;
            watcher.OnWindowClosed -= OnTargetClosed;
            watcher.OnWindowMinimized -= OnTargetMinimized;
            watcher.OnWindowMaximized -= OnTargetMaximized;
            watcher.OnWindowRestored -= OnTargetRestored;
            watcher.OnWindowNormalized -= OnTargetNormalized;
        }

        #endregion

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            StopInternal();
        }
    }
}

