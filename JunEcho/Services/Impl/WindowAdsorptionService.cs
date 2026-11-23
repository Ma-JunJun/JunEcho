using CommonModel.Settings;

using JunEcho.Model.Entities;
using JunEcho.Services;
using JunEcho.Threading;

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
        // 交互锁会被 UI 线程（Begin/EndInteraction）与钩子线程（OnTextInputLeave）共同读写。
        private volatile bool _interactionLocked;
        private volatile bool _pendingHide;
        // 最近一次成为吸附目标的顶层窗口句柄。交互结束时用它判断用户是否回到了目标窗口。
        private long _lastTargetRoot;
        private WindowRECT? _anchorRect;
        private Windows.Graphics.SizeInt32? _anchorSize;
        // 用户自己设定的主窗口宽度（物理像素）。吸附期间宽度只取这个值，绝不按目标窗口宽度回写。
        private int _userWidthPx;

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

        private bool IsAttached => _window is not null && _appWindow is not null && _dispatcher is not null;

        private void OnAppSettingsChanged(object? sender, AppSettingsChangedEventArgs e)
        {
            bool enabled = ReadEnabled(true);
            if (enabled == _settingsEnabled)
            {
                return;
            }

            _settingsEnabled = enabled;

            // Attach 之前只更新意图，不驱动监听：Attach() 末尾会按最新状态补一次应用。
            if (!IsAttached)
            {
                return;
            }

            UiThread.TryInvoke(_dispatcher, ApplyEffectiveState);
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

        public event Action<WindowRECT>? TargetGeometryChanged;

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

            // Attach 之前只记录意图：外壳在构造期夹取初始宽度会先触发一次尺寸变更，
            // 其吸附开关同步早于 App.OnLaunched 里的 Attach；Attach() 末尾会补一次应用。
            if (!IsAttached)
            {
                return;
            }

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

            var anchorRect = WindowHelper.GetWindowRECT(_window.GetWindowHandle());
            var anchorSize = _appWindow.Size;

            // 只接受可用的锚点：最小化/瞬态矩形不能成为后续吸附尺寸的来源。
            if (!IsUsableWindowRect(anchorRect) || anchorSize.Width <= 0 || anchorSize.Height <= 0)
            {
                return;
            }

            _anchorRect = anchorRect;
            _anchorSize = anchorSize;
            if (_userWidthPx <= 0)
            {
                _userWidthPx = anchorSize.Width;
            }

            _isAdsorbed = true;
        }

        /// <summary>
        /// 吸附期间主窗口的宽度只取用户设定值。
        /// 高度跟随目标窗口，但宽度不参与目标窗口的几何计算。
        /// </summary>
        private int AnchorWidth => _userWidthPx > 0 ? _userWidthPx : 0;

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
                            scale = WindowHelper.GetDpiForWindow(_window.GetWindowHandle()) / 96d;
                            if (scale <= 0)
                            {
                                scale = 1d;
                            }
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

        public void BeginInteraction()
        {
            _interactionLocked = true;
            _pendingHide = false;
        }

        public void EndInteraction(bool hideIfPending = true)
        {
            if (!_interactionLocked)
            {
                return;
            }

            _interactionLocked = false;
            if (!hideIfPending)
            {
                _pendingHide = false;
                return;
            }

            // 交互期间目标窗口已经失焦，或用户从本窗口转到了目标窗口以外的位置：按原语义隐藏。
            bool hide = _pendingHide || LeftToOutsideTarget();
            _pendingHide = false;
            if (!hide)
            {
                return;
            }

            UiThread.TryInvoke(_dispatcher, () => _appWindow?.Hide());
        }

        /// <summary>交互结束时的前台既不是本窗口也不是吸附目标，说明用户已经离开吸附场景。</summary>
        private bool LeftToOutsideTarget()
        {
            var foreground = WindowHelper.GetForegroundWindowHandle();
            if (foreground == 0)
            {
                return false;
            }

            if (_window is not null && foreground == _window.GetWindowHandle())
            {
                return false;
            }

            return _lastTargetRoot == 0 || (long)foreground != _lastTargetRoot;
        }

        public void UpdateWindowRect()
        {
            if (_window is null) return;

            var rect = WindowHelper.GetWindowRECT(_window.GetWindowHandle());
            // 最小化窗口会给出 -32000 附近的占位矩形，瞬态也可能为 0；这类值一律不采信。
            if (!IsUsableWindowRect(rect)) return;

            _windowRect = rect;

            // 尺寸变化里的宽度就是用户当前设定值；吸附期间我们只按这个宽度回写，
            // 因此这里更新不会引入目标窗口宽度。
            _userWidthPx = rect.Width;
        }

        private static bool IsUsableWindowRect(WindowRECT rect)
        {
            return rect.Width > 0 && rect.Height > 0
                   && rect.Left > -30000 && rect.Top > -30000;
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

            var foreground = WindowHelper.GetForegroundWindowHandle();

            // 新前台是本进程自己的窗口（主窗口 / 超级输入浮窗），或用户又回到了原吸附目标：
            // 都不算“吸附目标离开”，保持吸附画面；只停止跟随，重新获得输入焦点时会自动恢复。
            if (WindowHelper.IsOwnProcessWindow(foreground) ||
                (foreground != 0 && (long)foreground == _lastTargetRoot))
            {
                ClearTargetAndStopFollowing();
                return;
            }

            ClearTargetAndStopFollowing();

            // 用户正在本窗口输入时，目标窗口失焦不立即隐藏，避免刚点进输入框窗口就被收起。
            if (_interactionLocked)
            {
                _pendingHide = true;
                return;
            }

            UiThread.TryInvoke(_dispatcher, () =>
            {
                _appWindow?.Hide();
            });
        }

        /// <summary>清空当前吸附目标并停止跟随（不影响吸附开关本身）。</summary>
        private void ClearTargetAndStopFollowing()
        {
            ActiveTarget = null;
            TargetLeft?.Invoke();

            var oldRect = Interlocked.Exchange(ref _rectWatcher, null);
            if (oldRect is null)
            {
                return;
            }

            _ = Task.Run(() =>
            {
                UnsubscribeRectWatcherInstance(oldRect);
                oldRect.Stop();
                oldRect.Dispose();
            });
        }

        private void OnTextInputEnter(nint caretHwnd, nint rootHwnd, WindowPoint point, WindowRECT targetRect)
        {
            if (!IsActive) return;

            // 焦点落在本进程自己的窗口（主窗口、超级输入浮窗）上时不是吸附目标，不能自吸附。
            if (WindowHelper.IsOwnProcessWindow(rootHwnd))
            {
                return;
            }

            // Expose the target info for other pages to consume
            _lastTargetRoot = (long)rootHwnd;
            ActiveTarget = new AdsorptionTargetInfo(
                caretHwnd,
                rootHwnd,
                point,
                targetRect,
                WindowHelper.GetProcessName(rootHwnd),
                WindowHelper.GetWindowTitle(rootHwnd));
            TargetEntered?.Invoke(ActiveTarget);

            var oldRect = Interlocked.Exchange(ref _rectWatcher, null);

            UiThread.TryInvoke(_dispatcher, () =>
            {
                _rectWatcher = new WindowRectWatcher(rootHwnd);
                SubscribeRectWatcher();
                _rectWatcher.Start();
                if (_appWindow is not null && !_appWindow.IsVisible)
                {
                    VisibilityChanged?.Invoke(true);
                }
                Debug.WriteLine("Input focus detected");
                TargetGeometryChanged?.Invoke(targetRect);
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
            UiThread.TryInvoke(_dispatcher, () =>
            {
                VisibilityChanged?.Invoke(true);
                TargetGeometryChanged?.Invoke(target);
                RepositionRelativeToTarget(target);
            });
        }

        private void OnTargetRestored(nint hwnd, WindowRECT target)
        {
            if (target == null) return;
            UiThread.TryInvoke(_dispatcher, () =>
            {
                VisibilityChanged?.Invoke(true);
                TargetGeometryChanged?.Invoke(target);
                RepositionRelativeToTarget(target);
            });
        }

        private void OnTargetMaximized(nint hwnd, WindowRECT target)
        {

            UiThread.TryInvoke(_dispatcher, () => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetMinimized(nint hwnd, WindowRECT target)
        {
            
            UiThread.TryInvoke(_dispatcher, () => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetClosed(nint hwnd)
        {

            UiThread.TryInvoke(_dispatcher, () => VisibilityChanged?.Invoke(false));
        }

        private void OnTargetMoved(nint hwnd, WindowRECT target)
        {
            UiThread.TryInvoke(_dispatcher, () =>
            {
                if (_appWindow is null) return;
                EnsureAnchor();
                var width = AnchorWidth;
                if (width <= 0) return;
                TargetGeometryChanged?.Invoke(target);
                PlaceBesideTarget(target, width);
            });
        }

        private void OnTargetResized(nint hwnd, WindowRECT target)
        {
            UiThread.TryInvoke(_dispatcher, () =>
            {
                if (_appWindow is null) return;
                EnsureAnchor();
                var width = AnchorWidth;
                if (width <= 0 || target.Height <= 0) return;
                TargetGeometryChanged?.Invoke(target);
                // 只同步高度；宽度用用户设定值，目标变宽变窄都不参与。
                ApplyTargetHeight(width, target.Height);
                PlaceBesideTarget(target, width);
            });
        }

        #endregion

        #region Positioning

        /// <summary>
        /// 吸附跟随只同步高度：宽度始终取用户设定值，高度跟目标窗口。
        /// 先定尺寸再定位置，避免尺寸变化反过来挤压或改写水平位置。
        /// </summary>
        private void ApplyTargetHeight(int width, int targetHeight)
        {
            if (_appWindow is null || width <= 0 || targetHeight <= 0)
            {
                return;
            }

            _appWindow.Resize(new Windows.Graphics.SizeInt32(width, targetHeight));
        }

        /// <summary>
        /// 贴着目标窗口右侧摆放；右侧放不下时改贴左侧。
        /// 只用给定宽度计算水平位置，计算结果不回写宽度。
        /// </summary>
        private void PlaceBesideTarget(WindowRECT target, int width)
        {
            if (_appWindow is null || width <= 0)
            {
                return;
            }

            var left = (target.Right + width) > _desktopRect.Right
                ? target.Left - width
                : target.Right;

            _appWindow.Move(new Windows.Graphics.PointInt32(left, target.Top));
        }

        private void RepositionRelativeToTarget(WindowRECT target)
        {
            if (_window is null || _appWindow is null) return;

            EnsureAnchor();
            var width = AnchorWidth;
            if (width <= 0 || target.Height <= 0) return;

            ApplyTargetHeight(width, target.Height);
            PlaceBesideTarget(target, width);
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






