using JunEcho.Model.Entities;
using JunEcho.Services;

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

using WinUIEx;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// Manages window adsorption: monitors input focus and repositions the window to follow the target.
    /// Singleton — one instance per application.
    /// </summary>
    public sealed class WindowAdsorptionService : IWindowAdsorptionService
    {
        private Window? _window;
        private AppWindow? _appWindow;
        private DispatcherQueue? _dispatcher;

        private InputWindowWatcher? _inputWatcher;
        private WindowRectWatcher? _rectWatcher;
        private WindowRECT _desktopRect;
        private WindowRECT _windowRect;
        private bool _disposed;

        public bool IsActive { get; private set; }

        public WindowRECT WindowRect => _windowRect;

        /// <summary>
        /// Current target info. Set when text input focus enters a monitored window;
        /// cleared when focus leaves. Thread-safe via Interlocked.
        /// </summary>
        public AdsorptionTargetInfo? ActiveTarget { get; private set; }

        public event Action<AdsorptionTargetInfo>? TargetEntered;
        public event Action? TargetLeft;

        public event Action<bool>? VisibilityChanged;

        public HashSet<string> Whitelist { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Blacklist { get; } = new(StringComparer.OrdinalIgnoreCase)
        {
            "Explorer.EXE", "System", "Visual", "Debug"
        };

        /// <summary>
        /// Attach to the application window. Must be called once before Start().
        /// </summary>
        public void Attach(Window window, AppWindow appWindow)
        {
            _window = window;
            _appWindow = appWindow;
            _dispatcher = window.DispatcherQueue;
            _desktopRect = WindowHelper.GetWindowRECT(WindowHelper.GetDesktopWindowHandle());
            _windowRect = WindowHelper.GetWindowRECT(window.GetWindowHandle());
        }

        public void Start()
        {
            if (_window is null || _appWindow is null || _dispatcher is null)
                throw new InvalidOperationException("Attach() must be called before Start().");

            StopInternal();

            _inputWatcher = new InputWindowWatcher();
            _inputWatcher.OnTextInputEnter += OnTextInputEnter;
            _inputWatcher.OnWindowLeave += OnTextInputLeave;

            foreach (var item in Whitelist)
                _inputWatcher.Whitelist.Add(item);
            foreach (var item in Blacklist)
                _inputWatcher.Blacklist.Add(item);

            _inputWatcher.Start();
            IsActive = true;
        }

        public void Stop()
        {
            StopInternal();
            IsActive = false;
        }

        public void UpdateWindowRect()
        {
            if (_window is null) return;
            _windowRect = WindowHelper.GetWindowRECT(_window.GetWindowHandle());
        }

        private void StopInternal()
        {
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

        #region InputWatcher events

        private void OnTextInputLeave(nint caretHwnd, nint rootHwnd)
        {
            // Clear the exposed target info
            ActiveTarget = null;
            TargetLeft?.Invoke();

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

            _dispatcher?.TryEnqueue(() =>
            {
                _appWindow?.Hide();
            });
        }

        private void OnTextInputEnter(nint caretHwnd, nint rootHwnd, WindowPoint point, WindowRECT targetRect)
        {
            // Expose the target info for other pages to consume
            ActiveTarget = new AdsorptionTargetInfo(caretHwnd, rootHwnd, point, targetRect);
            TargetEntered?.Invoke(ActiveTarget);

            var oldRect = Interlocked.Exchange(ref _rectWatcher, null);

            _dispatcher?.TryEnqueue(() =>
            {
                _rectWatcher = new WindowRectWatcher(rootHwnd);
                SubscribeRectWatcher();
                _rectWatcher.Start();
                if (_appWindow is not null && !_appWindow.IsVisible)
                {
                    VisibilityChanged?.Invoke(true);
                }
                Debug.WriteLine("Input focus detected");
                RepositionRelativeToTarget(targetRect);
            });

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

        #region RectWatcher events

        private void OnTargetNormalized(nint hwnd, WindowRECT target)
        {
            if (target == null) return;
            _dispatcher?.TryEnqueue(() =>
            {
                VisibilityChanged?.Invoke(true);
                RepositionRelativeToTarget(target);
            });
        }

        private void OnTargetRestored(nint hwnd, WindowRECT target)
        {
            if (target == null) return;
            _dispatcher?.TryEnqueue(() =>
            {
                VisibilityChanged?.Invoke(true);
                RepositionRelativeToTarget(target);
            });
        }

        private void OnTargetMaximized(nint hwnd, WindowRECT target)
        {

            _dispatcher?.TryEnqueue(() => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetMinimized(nint hwnd, WindowRECT target)
        {
            
            _dispatcher?.TryEnqueue(() => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetClosed(nint hwnd)
        {

            _dispatcher?.TryEnqueue(() => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetMoved(nint hwnd, WindowRECT target)
        {
            _dispatcher?.TryEnqueue(() =>
            {
                if (_appWindow is null) return;
                if ((target.Right + _windowRect.Width) > _desktopRect.Right)
                    _appWindow.Move(new(target.Left - _windowRect.Width, target.Top));
                else
                    _appWindow.Move(new(target.Right, target.Top));
            });
        }

        private void OnTargetResized(nint hwnd, WindowRECT target)
        {
            _dispatcher?.TryEnqueue(() =>
            {
                if (_appWindow is null) return;
                _appWindow.Resize(new(_windowRect.Width, target.Height));
                if ((target.Right + _windowRect.Width) > _desktopRect.Right)
                    _appWindow.Move(new(target.Left + _windowRect.Width, target.Top));
                else
                    _appWindow.Move(new(target.Right, target.Top));
            });
        }

        #endregion

        #region Positioning

        private void RepositionRelativeToTarget(WindowRECT target)
        {
            if (_window is null || _appWindow is null) return;

            if ((target.Right + _windowRect.Width) > _desktopRect.Right)
                _window.Move(target.Left - _windowRect.Width, target.Top);
            else
                _window.Move(target.Right, target.Top);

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






