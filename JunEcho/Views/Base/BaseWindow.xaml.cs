using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;
using CommonModel.Theming;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.ViewModel.Base;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using Windows.UI;

using Win32Library.Window;

using WinUIEx;

namespace JunEcho.Views.Base
{
    public sealed partial class BaseWindow : Window
    {
        private const string WindowSkinDictionaryUri = "ms-appx:///Styles/Themes/WindowSkinStyle.xaml";

        private readonly BaseWindowVM ViewModel = App.Current.Services.GetService<BaseWindowVM>();
        private readonly IWindowAdsorptionService _adsorptionService;
        private readonly IThemeService? _themeService;
        private readonly IWindowAppearanceApplier _windowAppearance = new WindowAppearanceHelper();
        private bool _disposed;
        private bool _leaveApproved;
        private bool _leavePrompting;
        private bool _forceClose;

        public BaseWindow()
        {
            EnsureWindowSkinResources();

            InitializeComponent();

            _adsorptionService = App.Current.Services.GetService<IWindowAdsorptionService>()!;
            _adsorptionService.VisibilityChanged += OnAdsorptionVisibilityChanged;

            ExtendsContentIntoTitleBar = true;

            WeakReferenceMessenger.Default.Register<WindowMessage<object>, string>(
                this, Token.WINDOWN, MessageListenerProc);

            SizeChanged += OnSizeChanged;

            // Intercept close → hide instead
            AppWindow.Closing += OnAppWindowClosing;

            // 宽度上限由 WindowManager 在 WM_GETMINMAXINFO 中按 DPI 换算；
            // 最大化会绕过拖拽约束，因此禁用最大化并保留最小化/关闭。
            var windowManager = WindowManager.Get(this);
            windowManager.IsMinimizable = true;
            windowManager.IsMaximizable = false;

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsMinimizable = true;
                presenter.IsMaximizable = false;
            }

            // 窗口外壳消费主题契约：WinUI 侧内容由主模块 ThemeRuntimeHost 应用，
            // 这里只负责 Win32 侧外观（不透明度/DWM 背板/圆角/标题栏明暗）。
            _themeService = App.Current.Services.GetService<IThemeService>();
            if (_themeService is not null)
            {
                _themeService.ThemeChanged += OnThemeChanged;
            }

            windowBackgroundHost.Loaded += OnWindowBackgroundHostLoaded;
            Closed += OnWindowClosed;

            // 托盘菜单“设置”只负责显示窗口；导航由订阅方处理，外壳不直接操作 NavigationView。
            ViewModel.TrayShowRequested += () => ShowFromTray(requestSettings: false);
            ViewModel.TraySettingsRequested += () => ShowFromTray(requestSettings: true);

            // 首帧前就装好尺寸约束并按当前 DPI 夹取初始宽度，避免先按默认尺寸呈现再跳变。
            InstallMinMaxHook();
            EnsureWidthWithinLimit();

            // 不显示任何未合成的内容：先 cloak，等内容首帧合成后再揭示。
            HideUntilContentReady();
        }

        private void HideUntilContentReady()
        {
            SetCloaked(true);

            _revealTimer = DispatcherQueue.CreateTimer();
            _revealTimer.Interval = TimeSpan.FromMilliseconds(1500);
            _revealTimer.IsRepeating = false;
            _revealTimer.Tick += (_, _) =>
            {
                // 兜底：信号始终不来时照常显示，避免窗口永远不可见。
                QueueReveal();
            };
            _revealTimer.Start();

            _revealDelayTimer = DispatcherQueue.CreateTimer();
            _revealDelayTimer.Interval = TimeSpan.FromMilliseconds(200);
            _revealDelayTimer.IsRepeating = false;
            _revealDelayTimer.Tick += (_, _) => QueueReveal();
        }

        private void SetCloaked(bool cloaked)
        {
            int value = cloaked ? 1 : 0;
            try
            {
                DwmSetWindowAttribute(this.GetWindowHandle(), DwmwaCloak, ref value, sizeof(int));
            }
            catch
            {
            }
        }

        private void RevealWindow()
        {
            if (_revealed)
            {
                return;
            }

            _revealed = true;
            _revealTimer?.Stop();
            _revealTimer = null;
            _revealDelayTimer?.Stop();
            _revealDelayTimer = null;
            CompositionTarget.Rendering -= OnFirstCompositionFrame;

            // 顺序：先按“完全不透明 + 皮肤底色”设置好，再解除 cloak；
            // 解除后再单独恢复皮肤的真实不透明度，避免揭示瞬间出现半透明。
            _startupVeilVisible = false;
            startupVeil.Visibility = Visibility.Collapsed;
            ApplyWindowAppearance();
            SetCloaked(false);

            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                _opacityUnlocked = true;
                ApplyWindowAppearance();
            });
        }

        /// <summary>
        /// 排队一次低优先级揭示：CompositionTarget.Rendering 只表示渲染管线开始推进，
        /// 不能保证该帧已进入呈现队列；让出一轮消息循环再解除 cloak。
        /// </summary>
        private void QueueReveal()
        {
            if (_revealed || _revealQueued)
            {
                return;
            }

            _revealQueued = true;
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, RevealWindow);
        }

        /// <summary>
        /// 挂载窗口外壳专属样式字典。独立文件、独立挂载，不并入其它样式字典。
        /// 必须在 InitializeComponent 之前完成，控件创建时才能解析到默认样式。
        /// </summary>
        private static void EnsureWindowSkinResources()
        {
            if (Application.Current?.Resources is not ResourceDictionary resources)
            {
                return;
            }

            var uri = new Uri(WindowSkinDictionaryUri);
            foreach (var dictionary in resources.MergedDictionaries)
            {
                if (dictionary.Source == uri)
                {
                    return;
                }
            }

            resources.MergedDictionaries.Add(new ResourceDictionary { Source = uri });
        }

        private void OnWindowBackgroundHostLoaded(object sender, RoutedEventArgs e)
        {
            windowBackgroundHost.Loaded -= OnWindowBackgroundHostLoaded;
            ApplyWindowAppearance();
            EnsureWidthWithinLimit();

            InstallMinMaxHook();

            // 背景材质（尤其亚克力/云母）在首帧只露出桌面/强调色，内容层要晚一帧才合成。
            // 用不透明启动底色盖住首帧，等第一次合成完成后再撤掉，交还给完整皮肤。
            CompositionTarget.Rendering -= OnFirstCompositionFrame;
            CompositionTarget.Rendering += OnFirstCompositionFrame;
        }

        private void OnFirstCompositionFrame(object? sender, object e)
        {
            _renderedFrames++;
            if (_renderedFrames >= 2)
            {
                QueueReveal();
                return;
            }

            // 第二次合成回调未必按时到达（静态界面可能空闲），用短延迟兜底。
            _revealDelayTimer?.Start();
        }

        private const int WmGetMinMaxInfo = 0x0024;
        private const int GwlWndProc = -4;
        private const int DwmwaCloak = 13;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(nint hWnd, int attribute, ref int value, int size);

        private delegate nint WindowProc(nint hWnd, uint msg, nint wParam, nint lParam);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern nint SetWindowLongPtr(nint hWnd, int index, nint newProc);

        [DllImport("user32.dll")]
        private static extern nint CallWindowProc(nint oldProc, nint hWnd, uint msg, nint wParam, nint lParam);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(nint hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(nint hWnd);

        /// <summary>托盘图标左键：窗口已完成显示与激活，未请求页面跳转。</summary>
        public event EventHandler? ShowRequested;

        /// <summary>托盘菜单“设置”：窗口已完成显示与激活，订阅方负责导航到设置页。</summary>
        public event EventHandler? SettingsRequested;

        private void ShowFromTray(bool requestSettings)
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter &&
                presenter.State == OverlappedPresenterState.Minimized)
            {
                presenter.Restore();
            }

            if (!AppWindow.IsVisible)
            {
                AppWindow.Show(true);
            }

            Activate();
            var hwnd = this.GetWindowHandle();
            if (hwnd != 0)
            {
                SetForegroundWindow(hwnd);
            }

            ViewModel.IsVisiblity = true;

            if (requestSettings)
            {
                SettingsRequested?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                ShowRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        private double GetWindowScale()
        {
            var dpi = GetDpiForWindow(this.GetWindowHandle());
            return dpi == 0 ? 1d : dpi / 96d;
        }

        private WindowProc? _windowProc;
        private nint _oldWindowProc;

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfoPoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public MinMaxInfoPoint Reserved;
            public MinMaxInfoPoint MaxSize;
            public MinMaxInfoPoint MaxPosition;
            public MinMaxInfoPoint MinTrackSize;
            public MinMaxInfoPoint MaxTrackSize;
        }

        private void InstallMinMaxHook()
        {
            if (_windowProc is not null)
            {
                return;
            }

            _windowProc = OnWindowSubclassProc;
            _oldWindowProc = SetWindowLongPtr(
                this.GetWindowHandle(),
                GwlWndProc,
                Marshal.GetFunctionPointerForDelegate(_windowProc));
        }

        /// <summary>
        /// WM_GETMINMAXINFO 中按当前窗口 DPI 限制最大宽度，保证 600 DIP 在任意缩放下一致；
        /// 同时夹取 ptMaxSize，防止最大化路径绕过上限。
        /// </summary>
        private nint OnWindowSubclassProc(nint hWnd, uint msg, nint wParam, nint lParam)
        {
            // 最大化在标题栏按钮/快捷键等路径上都会被阻断；宽度上限本身也由下方 ptMaxSize 兜底。
            if (msg == 0x0112 && ((long)wParam & 0xFFF0) == 0xF030)
            {
                return nint.Zero;
            }

            if (msg == WmGetMinMaxInfo && lParam != nint.Zero)
            {
                var dpi = GetDpiForWindow(hWnd);
                if (dpi == 0)
                {
                    dpi = 96;
                }

                var maxWidth = (int)Math.Round(WindowShellLimits.MaxWidthDip * dpi / 96d);
                var minWidth = (int)Math.Round(WindowShellLimits.MinWidthDip * dpi / 96d);
                var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
                if (info.MaxTrackSize.X > maxWidth)
                {
                    info.MaxTrackSize.X = maxWidth;
                }

                if (info.MaxSize.X > maxWidth)
                {
                    info.MaxSize.X = maxWidth;
                }

                if (info.MinTrackSize.X < minWidth)
                {
                    info.MinTrackSize.X = minWidth;
                }

                Marshal.StructureToPtr(info, lParam, false);
            }

            return CallWindowProc(_oldWindowProc, hWnd, msg, wParam, lParam);
        }

        private bool _clampingWidth;
        private bool _startupVeilVisible = true;
        private bool _revealed;
        private bool _revealQueued;
        private bool _opacityUnlocked;
        private int _renderedFrames;
        private DispatcherQueueTimer? _revealTimer;
        private DispatcherQueueTimer? _revealDelayTimer;

        /// <summary>
        /// 兜底夹取：拖拽 resize 已由 WindowManager 的 WM_GETMINMAXINFO 限制，
        /// 这里覆盖初始尺寸、代码设置和系统贴靠等绕过路径。
        /// </summary>
        private void EnsureWidthWithinLimit()
        {
            if (_clampingWidth)
            {
                return;
            }

            var scale = windowBackgroundHost.XamlRoot?.RasterizationScale ?? GetWindowScale();
            var size = AppWindow.Size;
            var widthDip = size.Width / scale;
            if (widthDip >= WindowShellLimits.MinWidthDip && widthDip <= WindowShellLimits.MaxWidthDip)
            {
                return;
            }

            var targetDip = Math.Clamp(widthDip, WindowShellLimits.MinWidthDip, WindowShellLimits.MaxWidthDip);
            _clampingWidth = true;
            try
            {
                var targetPhysicalWidth = (int)Math.Round(targetDip * scale);
                AppWindow.Resize(new Windows.Graphics.SizeInt32(targetPhysicalWidth, size.Height));
            }
            finally
            {
                _clampingWidth = false;
            }
        }

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            // 首次显示前（theme.Load() 在 Activate() 之前）同步应用，
            // 保证首帧就使用已保存皮肤的背板/明暗/圆角，不出现默认材质帧。
            if (!AppWindow.IsVisible)
            {
                ApplyWindowAppearance();
                return;
            }

            // 可见后：主模块的 ThemeRuntimeHost 同步应用内容层样式，
            // 这里排到 UI 队列末尾，保证窗口级设置最终生效。
            DispatcherQueue.TryEnqueue(ApplyWindowAppearance);
        }

        private void ApplyWindowAppearance()
        {
            if (_themeService is null)
            {
                return;
            }

            var style = _themeService.ResolveWindow();
            nint hwnd = this.GetWindowHandle();
            if (hwnd == 0)
            {
                return;
            }

            bool darkMode = style.Variant switch
            {
                ThemeVariant.Dark => true,
                ThemeVariant.Light => false,
                _ => windowBackgroundHost.ActualTheme == ElementTheme.Dark
            };

            _windowAppearance.SetWindowOpacity(hwnd, _opacityUnlocked ? style.Opacity : 1d);
            _windowAppearance.SetImmersiveDarkMode(hwnd, darkMode);
            _windowAppearance.SetWindowCornerPreference(hwnd, style.CornerRadius);
            _windowAppearance.ApplyBackdrop(hwnd, style.Surface, style.BackgroundColor, darkMode);

            if (_startupVeilVisible)
            {
                startupVeil.Background = CreateOpaqueBrush(style.BackgroundColor);
            }

            if (style.Surface == ThemeSurfaceKind.Transparent)
            {
                _windowAppearance.ExtendFrameIntoClientArea(hwnd);
            }

            ApplyShellChrome(style);
        }

        /// <summary>
        /// 应用外壳自身的圆角与边框。颜色/字体/背景画刷仍由主题契约驱动内容层，避免与控件级样式耦合。
        /// </summary>
        private void ApplyShellChrome(ResolvedWindowStyle style)
        {
            windowBackgroundHost.CornerRadius = new CornerRadius(style.CornerRadius);
            windowBackgroundHost.BorderThickness = new Thickness(style.Style.BorderThickness?.Value ?? 0d);
            windowBackgroundHost.BorderBrush = CreateBrush(style.Style.GetColor(ThemeColorSlot.Border));

            // 窗口整体不透明度由 Win32 分层窗口统一控制，内容层不重复叠乘。
            windowBackgroundHost.Opacity = 1d;
        }

        private static SolidColorBrush CreateOpaqueBrush(string? hex)
        {
            if (!ThemeColor.TryParse(hex, out var argb))
            {
                return new SolidColorBrush(Color.FromArgb(255, 31, 31, 31));
            }

            return new SolidColorBrush(Color.FromArgb(
                255,
                ThemeColor.GetR(argb),
                ThemeColor.GetG(argb),
                ThemeColor.GetB(argb)));
        }

        private static SolidColorBrush? CreateBrush(string? hex)
        {            if (!ThemeColor.TryParse(hex, out var argb))
            {
                return null;
            }

            return new SolidColorBrush(Color.FromArgb(
                ThemeColor.GetA(argb),
                ThemeColor.GetR(argb),
                ThemeColor.GetG(argb),
                ThemeColor.GetB(argb)));
        }

        private void OnWindowClosed(object sender, WindowEventArgs args)
        {
            _revealTimer?.Stop();
            _revealTimer = null;
            _revealDelayTimer?.Stop();
            _revealDelayTimer = null;
            if (_themeService is not null)
            {
                _themeService.ThemeChanged -= OnThemeChanged;
            }
            _adsorptionService.VisibilityChanged -= OnAdsorptionVisibilityChanged;
        }

        private void MessageListenerProc(object recipient, WindowMessage<object> message)
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                switch (message.action)
                {
                    case WindowEventType.SHOW:
                        AppWindow.Show(true);
                        ViewModel.IsVisiblity = true;
                        break;

                    case WindowEventType.HIDE:
                        if (!await RequestLeaveAsync())
                        {
                            return;
                        }
                        AppWindow.Hide();
                        ViewModel.IsVisiblity = false;
                        _leaveApproved = false;
                        break;

                    case WindowEventType.CLOASE:
                        if (!await RequestLeaveAsync())
                        {
                            return;
                        }
                        _disposed = true;
                        _forceClose = true;
                        Close();
                        break;

                    case WindowEventType.ADSORPTION:
                        _adsorptionService.Start();
                        Task.Run(() =>
                        {
                            WindowHelper.NoActivateWindow(this.GetWindowHandle());
                        });
                        break;

                    case WindowEventType.UNADSORPTION:
                        _adsorptionService.Stop();
                        Task.Run(() =>
                        {
                            WindowHelper.ActivateWindow(this.GetWindowHandle());
                        });
                        break;
                }
            });
        }

        private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (_forceClose)
            {
                _forceClose = false;
                return;
            }

            if (_disposed)
            {
                return;
            }

            // 关闭按钮：先同步取消本次关闭，等页面确认后再决定是否隐藏。
            args.Cancel = true;
            if (!await RequestLeaveAsync())
            {
                return;
            }

            sender.Hide();
            ViewModel.IsVisiblity = false;
            _leaveApproved = false;
        }

        private void OnSizeChanged(object sender, WindowSizeChangedEventArgs args)
        {
            EnsureWidthWithinLimit();
            _adsorptionService.UpdateWindowRect();

            if (ViewModel.AutoAdsorptionMode)
            {
                ViewModel.SetAdsorptionStateCommand.Execute(true);
                return;
            }
            ViewModel.SetAdsorptionStateCommand.Execute(false);
        }

        private async void OnAdsorptionVisibilityChanged(bool visible)
        {
            if (visible)
            {
                AppWindow.Show(true);
            }
            else
            {
                if (!await RequestLeaveAsync())
                {
                    return;
                }
                AppWindow.Hide();
                _leaveApproved = false;
            }
            ViewModel.IsVisiblity = visible;
        }

        /// <summary>向当前导航页询问是否允许离开；未实现守卫的页面直接放行。</summary>
        private async Task<bool> RequestLeaveAsync()
        {
            if (_leaveApproved)
            {
                return true;
            }

            if (_leavePrompting)
            {
                return false;
            }

            if (FindNavigationFrame(windowBackgroundHost)?.Content is not IFrameLeaveGuard guard)
            {
                return true;
            }

            _leavePrompting = true;
            try
            {
                if (!await guard.TryLeaveAsync())
                {
                    return false;
                }
            }
            finally
            {
                _leavePrompting = false;
            }

            _leaveApproved = true;
            return true;
        }

        private static Microsoft.UI.Xaml.Controls.Frame? FindNavigationFrame(DependencyObject node)
        {
            if (node is Microsoft.UI.Xaml.Controls.Frame frame)
            {
                return frame;
            }

            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++)
            {
                var found = FindNavigationFrame(VisualTreeHelper.GetChild(node, i));
                if (found is not null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
