using CommonModel.Settings;

using JunEcho.Model.Entities;
using JunEcho.Services;

using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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
        private readonly IAppSettingsService? _settings;
        private Window? _window;
        private AppWindow? _appWindow;
        private DispatcherQueue? _dispatcher;

        private InputWindowWatcher? _inputWatcher;
        private WindowRectWatcher? _rectWatcher;
        private WindowRECT _desktopRect;
        private WindowRECT _windowRect;
        private bool _disposed;
        private bool _requestedActive;
        private bool _settingsEnabled = true;
        private bool _isAdsorbed;
        private WindowRECT? _anchorRect;
        private Windows.Graphics.SizeInt32? _anchorSize;

        public WindowAdsorptionService(IAppSettingsService? settings = null)
        {
            _settings = settings;
            if (_settings is not null)
            {
                _settingsEnabled = ReadEnabled(true);
                _settings.Changed += OnAppSettingsChanged;
            }
        }

        private bool ReadEnabled(bool fallback)
        {
            try
            {
                return _settings?.AdsorptionEnabled ?? fallback;
            }
            catch
            {
                return fallback;
            }
        }

        private void OnAppSettingsChanged(object? sender, AppSettingsChangedEventArgs e)
        {
            bool enabled = ReadEnabled(true);
            if (enabled == _settingsEnabled)
            {
                return;
            }

            _settingsEnabled = enabled;
            if (_dispatcher is null)
            {
                ApplyEffectiveState();
            }
            else
            {
                _dispatcher.TryEnqueue(ApplyEffectiveState);
            }
        }

        /// <summary>按“用户要求启用 + 全局开关允许”决定是否真正监听。</summary>
        private void ApplyEffectiveState()
        {
            if (_disposed)
            {
                return;
            }

            bool shouldRun = _requestedActive && _settingsEnabled;
            if (shouldRun == IsActive)
            {
                return;
            }

            if (shouldRun)
            {
                StartInternal();
            }
            else
            {
                StopInternalAndRestore();
            }
        }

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

        private readonly object _filterLock = new();

        private readonly HashSet<string> _whitelist = new(StringComparer.OrdinalIgnoreCase);

        private readonly HashSet<string> _blacklist = new(StringComparer.OrdinalIgnoreCase)
        {
            "Explorer.EXE", "System", "Visual", "Debug"
        };

        public IReadOnlyList<string> WhitelistPatterns
        {
            get
            {
                lock (_filterLock)
                {
                    return _whitelist.ToArray();
                }
            }
        }

        public IReadOnlyList<string> BlacklistPatterns
        {
            get
            {
                lock (_filterLock)
                {
                    return _blacklist.ToArray();
                }
            }
        }

        public void SetFilterPatterns(
            IReadOnlyCollection<string>? whitelist = null,
            IReadOnlyCollection<string>? blacklist = null)
        {
            if (_disposed)
            {
                return;
            }

            lock (_filterLock)
            {
                if (whitelist is not null)
                {
                    _whitelist.Clear();
                    foreach (var pattern in whitelist)
                    {
                        if (!string.IsNullOrWhiteSpace(pattern))
                        {
                            _whitelist.Add(pattern.Trim());
                        }
                    }
                }

                if (blacklist is not null)
                {
                    _blacklist.Clear();
                    foreach (var pattern in blacklist)
                    {
                        if (!string.IsNullOrWhiteSpace(pattern))
                        {
                            _blacklist.Add(pattern.Trim());
                        }
                    }
                }
            }

            // 运行中以重启监听的方式应用新规则，避免 Hook 线程读到半更新的集合。
            if (IsActive)
            {
                StartInternal();
            }
        }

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

            // 设置层在 Attach 之前就变更时，这里补一次应用。
            ApplyEffectiveState();
        }

        public void Start()
        {
            _requestedActive = true;
            ApplyEffectiveState();
        }

        public void Stop()
        {
            _requestedActive = false;
            StopInternalAndRestore();
        }

        private void StartInternal()
        {
            if (_window is null || _appWindow is null || _dispatcher is null)
                throw new InvalidOperationException("Attach() must be called before Start().");

            StopInternal();

            _inputWatcher = new InputWindowWatcher();
            _inputWatcher.OnTextInputEnter += OnTextInputEnter;
            _inputWatcher.OnWindowLeave += OnTextInputLeave;

            foreach (var item in WhitelistPatterns)
                _inputWatcher.Whitelist.Add(item);
            foreach (var item in BlacklistPatterns)
                _inputWatcher.Blacklist.Add(item);

            _inputWatcher.Start();
            IsActive = true;
        }

        private void StopInternalAndRestore()
        {
            StopInternal();
            IsActive = false;
            RestoreAnchor();
        }

        /// <summary>记录第一次被吸附移动前的位置与尺寸，只记录一次。</summary>
        private void EnsureAnchor()
        {
            if (_isAdsorbed || _window is null || _appWindow is null)
            {
                return;
            }

            _anchorRect = WindowHelper.GetWindowRECT(_window.GetWindowHandle());
            _anchorSize = _appWindow.Size;
            _isAdsorbed = true;
        }

        /// <summary>关闭吸附时把窗口恢复到吸附前的位置与尺寸，避免卡在半吸附状态。</summary>
        private void RestoreAnchor()
        {
            if (!_isAdsorbed)
            {
                return;
            }

            _isAdsorbed = false;
            try
            {
                if (_anchorSize is { } size)
                {
                    // 还原时按窗口当前 DPI 把宽度夹到外壳上限，避免还原出超宽窗口。
                    double scale = 1d;
                    try
                    {
                        if (_window is not null)
                        {
                            scale = _window.GetDpiForWindow() / 96d;
                        }
                    }
                    catch
                    {
                    }

                    var maxWidth = (int)Math.Round(WindowShellLimits.MaxWidthDip * scale);
                    var minWidth = (int)Math.Round(WindowShellLimits.MinWidthDip * scale);
                    var width = maxWidth > 0 ? Math.Min(size.Width, maxWidth) : size.Width;
                    if (minWidth > 0)
                    {
                        width = Math.Max(width, minWidth);
                    }
                    _appWindow?.Resize(new Windows.Graphics.SizeInt32(width, size.Height));
                }

                if (_anchorRect is { } rect)
                {
                    _appWindow?.Move(new Windows.Graphics.PointInt32(rect.Left, rect.Top));
                }
            }
            catch
            {
            }

            _anchorRect = null;
            _anchorSize = null;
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
                        oldRect.Stop();
                        oldRect.Dispose();
                    }
                });
            }
        }

        #region InputWatcher events

        private void OnTextInputLeave(nint caretHwnd, nint rootHwnd)
        {
            if (!IsActive) return;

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
            if (!IsActive) return;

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
                EnsureAnchor();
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
                EnsureAnchor();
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

            EnsureAnchor();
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
            if (_settings is not null)
            {
                _settings.Changed -= OnAppSettingsChanged;
            }
            StopInternal();
        }
    }
}






