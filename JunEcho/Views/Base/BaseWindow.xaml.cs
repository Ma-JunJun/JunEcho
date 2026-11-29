using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;
using CommonModel.Settings;
using CommonModel.Theming;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Localization;
using JunEcho.Model.Entities;
using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.Threading;
using JunEcho.ViewModel.Base;
using JunEcho.ViewModel.Pages;
using JunEcho.Views.Pages;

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

        private readonly BaseWindowVM ViewModel;
        private readonly IWindowAdsorptionService _adsorptionService;
        private readonly IThemeService? _themeService;
        private readonly IWindowAppearanceApplier _windowAppearance = new WindowAppearanceHelper();
        private readonly IAppSettingsService? _appSettings;
        private readonly IScriptSearchService _searchService;
        private readonly Lazy<INotificationService> _notifications;
        private readonly INavigationService _navigation;
        private readonly ILocalizationService _localization;
        private readonly MainPage _mainPage;
        private SuperInputWindow? _superInputWindow;
        private bool _adsorptionActive;
        private bool _disposed;
        private bool _leaveApproved;
        private bool _leavePrompting;
        private bool _forceClose;
        private bool _closing;
        private bool _windowClosed;

        public BaseWindow(
            BaseWindowVM viewModel,
            IWindowAdsorptionService adsorptionService,
            IThemeService? themeService,
            IAppSettingsService? appSettings,
            IScriptSearchService searchService,
            Lazy<INotificationService> notifications,
            MainPageVM mainPageViewModel,
            INavigationService navigationService,
            ILocalizationService localization)
        {
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _adsorptionService = adsorptionService ?? throw new ArgumentNullException(nameof(adsorptionService));
            _themeService = themeService;
            _appSettings = appSettings;
            _searchService = searchService ?? throw new ArgumentNullException(nameof(searchService));
            _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            _navigation = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));

            EnsureWindowSkinResources();

            // ViewModel 必须在 InitializeComponent 之前赋值：托盘与上下文菜单的 x:Bind 首绑依赖它。
            InitializeComponent();

            // TaskbarIcon 的 ToolTipText 不是可稳定走 x:Uid 的本地化表面，托盘菜单也不在视觉树内，
            // 因此统一在创建后按资源 key 赋值。
            taskbarIcon.ToolTipText = _localization.Get("Shell_Tray_Tooltip");
            TraySettingsItem.Text = _localization.Get("Shell_Tray_Settings");
            TrayExitItem.Text = _localization.Get("Shell_Tray_Exit");

            // 主页面由外壳创建后装入，页面自身不再回查容器。
            _mainPage = new MainPage(
                mainPageViewModel ?? throw new ArgumentNullException(nameof(mainPageViewModel)),
                _navigation,
                _localization);
            MainHost.Content = _mainPage;

            _adsorptionService.VisibilityChanged += OnAdsorptionVisibilityChanged;
            _adsorptionService.TargetEntered += OnAdsorptionTargetEntered;
            _adsorptionService.TargetGeometryChanged += OnAdsorptionTargetGeometryChanged;

            // 超级输入浮窗只由外壳按“吸附状态 + 设置开关”协调创建/销毁。
            if (_appSettings is not null)
            {
                _appSettings.Changed += OnAppSettingsChanged;
            }

            ExtendsContentIntoTitleBar = true;

            WeakReferenceMessenger.Default.Register<WindowMessage<object>, string>(
                this, Token.WINDOWN, MessageListenerProc);

            SizeChanged += OnSizeChanged;

            // Intercept close → hide instead
            AppWindow.Closing += OnAppWindowClosing;
            AppWindow.Changed += OnAppWindowChanged;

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
            if (_themeService is not null)
            {
                _themeService.ThemeChanged += OnThemeChanged;
            }

            windowBackgroundHost.Loaded += OnWindowBackgroundHostLoaded;
            Closed += OnWindowClosed;

            // 托盘菜单“设置”只负责显示窗口；导航由订阅方处理，外壳不直接操作 NavigationView。
            ViewModel.TrayShowRequested += OnTrayShowRequested;
            ViewModel.TraySettingsRequested += OnTraySettingsRequested;

            // 首帧前就装好尺寸约束并按当前 DPI 夹取初始宽度，避免先按默认尺寸呈现再跳变。
            InstallMinMaxHook();
            EnsureWidthWithinLimit();

            // 不显示任何未合成的内容：先 cloak，等内容首帧合成后再揭示。
            HideUntilContentReady();
        }

        private void OnTrayShowRequested() => ShowFromTray(requestSettings: false);

        private void OnTraySettingsRequested() => ShowFromTray(requestSettings: true);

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
            try
            {
                WindowAppearanceHelper.SetDwmCloak(this.GetWindowHandle(), cloaked);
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

            UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Low, () =>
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
            UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Low, RevealWindow);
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
        private const int WmActivate = 0x0006;
        private const int WmMouseActivate = 0x0021;
        private const int WaInactive = 0;
        private const int HtClient = 1;
        private const int MaActivate = 1;
        private const int GwlWndProc = -4;

        private delegate nint WindowProc(nint hWnd, uint msg, nint wParam, nint lParam);

        // 这两项保留在主程序，不迁入 Win32Library：
        // 子类化靠字段持有 WindowProc 委托存活，卸载时必须先恢复旧 proc 再释放委托；
        // 转发必须走 CallWindowProc，换成 DefWindowProc 会绕过 WinUI/WinUIEx 的 proc 链；
        // x64 下也不能用 SetWindowLong 代替 SetWindowLongPtr。
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern nint SetWindowLongPtr(nint hWnd, int index, nint newProc);

        [DllImport("user32.dll")]
        private static extern nint CallWindowProc(nint oldProc, nint hWnd, uint msg, nint wParam, nint lParam);

        /// <summary>托盘图标左键：窗口已完成显示与激活，未请求页面跳转。</summary>
        public event EventHandler? ShowRequested;

        /// <summary>托盘菜单“设置”：窗口已完成显示与激活，订阅方负责导航到设置页。</summary>
        public event EventHandler? SettingsRequested;

        private void ShowFromTray(bool requestSettings)
        {
            // 吸附不可选中状态下，托盘唤出要临时放开激活，否则窗口无法前置/聚焦。
            EnableInteraction();

            // 托盘唤出只显示主窗口：抑制并收起浮窗，两条唤出路径都不带出超级输入。
            SuppressSuperInputForTray();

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
                WindowHelper.SetForegroundWindow(hwnd);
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
            var dpi = WindowHelper.GetDpiForWindow(this.GetWindowHandle());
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
            // 吸附期间窗口默认 NOACTIVATE；用户点到客户区时临时允许激活，
            // 并在同一击内放开，让这次点击既能激活窗口也能落到输入控件上。
            if (msg == WmMouseActivate && _adsorptionNoActivate && ((long)lParam & 0xFFFF) == HtClient)
            {
                EnableInteraction();
                return (nint)MaActivate;
            }

            // 窗口失去激活（点到别的窗口 / 本窗口被收起）：立刻收回临时激活，恢复“不可选中”。
            if (msg == WmActivate && ((long)wParam & 0xFFFF) == WaInactive)
            {
                ExitInteraction();
            }

            // 最大化在标题栏按钮/快捷键等路径上都会被阻断；宽度上限本身也由下方 ptMaxSize 兜底。
            if (msg == 0x0112 && ((long)wParam & 0xFFF0) == 0xF030)
            {
                return nint.Zero;
            }

            if (msg == WmGetMinMaxInfo && lParam != nint.Zero)
            {
                var dpi = WindowHelper.GetDpiForWindow(hWnd);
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

        /// <summary>
        /// 吸附期间临时解除 WS_EX_NOACTIVATE，让本窗口能被点击激活并拿到键盘焦点。
        /// 只切换扩展样式位，不动 Z 序、不调用 SWP_FRAMECHANGED，所以不会闪烁、
        /// 不改尺寸/位置，也不会重新触发吸附。UI 线程调用，幂等。
        /// </summary>
        private void EnableInteraction()
        {
            if (!_adsorptionNoActivate || _interactionOverride)
            {
                return;
            }

            _interactionOverride = true;
            WindowHelper.SetNoActivate(this.GetWindowHandle(), false);

            // 交互期间目标窗口失焦不立即隐藏，交互结束后再按需补隐藏。
            _adsorptionService.BeginInteraction();
        }

        /// <summary>
        /// 收回临时激活，恢复 WS_EX_NOACTIVATE，继续保持“吸附时不抢焦点”。
        /// 只改样式位，不激活任何窗口，不会把目标窗口挤掉前台。
        /// </summary>
        private void ExitInteraction()
        {
            if (!_interactionOverride)
            {
                return;
            }

            _interactionOverride = false;
            if (_adsorptionNoActivate)
            {
                WindowHelper.SetNoActivate(this.GetWindowHandle(), true);
            }

            _adsorptionService.EndInteraction();
        }

        private bool _clampingWidth;
        private bool _startupVeilVisible = true;
        private bool _revealed;
        private bool _revealQueued;
        private bool _opacityUnlocked;
        private bool _adsorptionNoActivate;
        private bool _interactionOverride;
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
            // 未完成首次布局时尺寸可能为 0，此时不能按 0 去夹取，否则会把高度一起写成 0。
            if (size.Width <= 0 || size.Height <= 0 || scale <= 0)
            {
                return;
            }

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
            UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Normal, ApplyWindowAppearance);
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
            if (_windowClosed)
            {
                return;
            }

            _windowClosed = true;

            _revealTimer?.Stop();
            _revealTimer = null;
            _revealDelayTimer?.Stop();
            _revealDelayTimer = null;
            CompositionTarget.Rendering -= OnFirstCompositionFrame;

            if (_themeService is not null)
            {
                _themeService.ThemeChanged -= OnThemeChanged;
            }

            _adsorptionService.VisibilityChanged -= OnAdsorptionVisibilityChanged;
            _adsorptionService.TargetEntered -= OnAdsorptionTargetEntered;
            _adsorptionService.TargetGeometryChanged -= OnAdsorptionTargetGeometryChanged;
            AppWindow.Changed -= OnAppWindowChanged;
            AppWindow.Closing -= OnAppWindowClosing;
            SizeChanged -= OnSizeChanged;
            windowBackgroundHost.Loaded -= OnWindowBackgroundHostLoaded;

            if (_appSettings is not null)
            {
                _appSettings.Changed -= OnAppSettingsChanged;
            }

            ViewModel.TrayShowRequested -= OnTrayShowRequested;
            ViewModel.TraySettingsRequested -= OnTraySettingsRequested;
            ViewModel.Detach();

            // 显式卸载主页面：让 MainPage.Unloaded 里的信使退订确定执行（不会被 GC 时机左右）。
            MainHost.Content = null;

            // 静态信使持有窗口引用，关窗必须退订，否则重建窗口会收到两遍消息。
            WeakReferenceMessenger.Default.UnregisterAll(this);

            CloseSuperInputWindow();
        }

        private void MessageListenerProc(object recipient, WindowMessage<object> message)
        {
            UiThread.TryInvoke(DispatcherQueue, async () =>
            {
                switch (message.action)
                {
                    case WindowEventType.SHOW:
                        // 吸附不可选中状态下，显示并前置需要临时放开激活。
                        EnableInteraction();
                        AppWindow.Show(true);
                        ViewModel.IsVisiblity = true;
                        break;

                    case WindowEventType.HIDE:
                        if (!await RequestLeaveAsync(_mainPage.NavigationFrame))
                        {
                            return;
                        }
                        ExitInteraction();
                        AppWindow.Hide();
                        ViewModel.IsVisiblity = false;
                        _leaveApproved = false;
                        break;

                    case WindowEventType.CLOASE:
                        // 收口单飞：在离开确认之前就占位，重复关闭消息不会并发进入收口。
                        if (_closing)
                        {
                            return;
                        }

                        _closing = true;
                        try
                        {
                            if (!await RequestLeaveAsync(_mainPage.NavigationFrame))
                            {
                                _closing = false;
                                return;
                            }

                            ExitInteraction();
                            // 先等在途导航退出并清缓存，再置关闭标记；顺序颠倒会让导航把页面写回正在关闭的宿主。
                            await _navigation.ShutdownAsync();
                            _disposed = true;
                            _forceClose = true;
                            Close();
                            // 由关闭路径统一退出，避免 TaskExitClick 发完消息就 Application.Exit。
                            Application.Current.Exit();
                        }
                        finally
                        {
                            _closing = false;
                        }
                        break;

                    case WindowEventType.ADSORPTION:
                        _adsorptionService.EndInteraction(false);
                        _adsorptionNoActivate = true;
                        _interactionOverride = false;
                        _adsorptionActive = true;
                        _adsorptionService.Start();
                        // 改扩展样式位、创建浮窗这类副作用一律延后到当前布局周期之外，
                        // 不插在吸附几何通知之间，避免瞬态尺寸被采样后回写。
                        var adsorptionHwnd = this.GetWindowHandle();
                        UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Low, () =>
                        {
                            WindowHelper.NoActivateWindow(adsorptionHwnd);
                            SyncSuperInputWindow();
                        });
                        break;

                    case WindowEventType.UNADSORPTION:
                        CloseSuperInputWindow();
                        _adsorptionActive = false;
                        _adsorptionService.Stop();
                        _adsorptionService.EndInteraction(false);
                        _adsorptionNoActivate = false;
                        _interactionOverride = false;
                        var unadsorptionHwnd = this.GetWindowHandle();
                        UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Low,
                            () => WindowHelper.ActivateWindow(unadsorptionHwnd));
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
            if (!await RequestLeaveAsync(_mainPage.NavigationFrame))
            {
                return;
            }

            ExitInteraction();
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
                if (_adsorptionActive && _appSettings?.SuperInputEnabled == true)
                {
                    _superInputWindow?.Present();
                }
            }
            else
            {
                if (!await RequestLeaveAsync(_mainPage.NavigationFrame))
                {
                    return;
                }
                _superInputWindow?.Dismiss();
                ExitInteraction();
                AppWindow.Hide();
                _leaveApproved = false;
            }
            ViewModel.IsVisiblity = visible;
        }

        /// <summary>
        /// 主窗口可见性变化（含吸附服务直接隐藏的路径）同步到浮窗：
        /// 主窗口收起时浮窗一并隐藏，重新显示时再贴回目标底部。
        /// </summary>
        private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
        {
            if (!args.DidVisibilityChange || _superInputWindow is null)
            {
                return;
            }

            if (!sender.IsVisible)
            {
                _superInputWindow.Dismiss();
                return;
            }

            // 托盘唤出主窗口不是"吸附进入目标"，此时不跟随显示浮窗。
            if (IsSuperInputSuppressed())
            {
                _superInputWindow.Dismiss();
                return;
            }

            if (_adsorptionActive && _appSettings?.SuperInputEnabled == true)
            {
                _superInputWindow.Present();
            }
        }

        private DateTime _superInputSuppressedUntil = DateTime.MinValue;

        /// <summary>托盘唤出期间（短窗口内）抑制浮窗跟随显示，避免被"显示主窗口"顺带带出来。</summary>
        private bool IsSuperInputSuppressed() => DateTime.UtcNow < _superInputSuppressedUntil;

        private void SuppressSuperInputForTray()
        {
            _superInputSuppressedUntil = DateTime.UtcNow.AddMilliseconds(800);
            _superInputWindow?.Dismiss();
        }

        /// <summary>
        /// 超级输入浮窗的协调入口：只有“吸附进行中 + 设置打开 + 有明确目标窗口”时才存在，
        /// 输入、候选、上屏与定位都在浮窗自己的文件里。
        /// </summary>
        private void OnAppSettingsChanged(object? sender, AppSettingsChangedEventArgs e)
        {
            var isSuperInputChange = false;
            foreach (var key in e.Keys)
            {
                if (key.StartsWith("superInput", StringComparison.Ordinal))
                {
                    isSuperInputChange = true;
                    break;
                }
            }

            if (!isSuperInputChange)
            {
                return;
            }

            UiThread.TryInvoke(DispatcherQueue, SyncSuperInputWindow);
        }

        private void OnAdsorptionTargetEntered(AdsorptionTargetInfo info)
        {
            UiThread.TryInvoke(DispatcherQueue, () =>
            {
                if (_appSettings?.SuperInputEnabled != true || !_adsorptionActive)
                {
                    return;
                }

                EnsureSuperInputWindow();
                _superInputWindow?.AttachTarget(info.RootHwnd, _appSettings.SuperInputBottomOffset);
                _superInputWindow?.UpdateTargetGeometry(info.TargetRect);
                _superInputWindow?.Present();
            });
        }

        /// <summary>吸附服务是目标几何的唯一发布方，这里只转发给浮窗。</summary>
        private void OnAdsorptionTargetGeometryChanged(Win32Library.Common.Core.WindowRECT rect)
        {
            if (_superInputWindow is null)
            {
                return;
            }

            var overlay = _superInputWindow;
            var geometry = rect;
            UiThread.TryInvoke(DispatcherQueue, () => overlay.UpdateTargetGeometry(geometry));
        }

        private void SyncSuperInputWindow()
        {
            if (_appSettings is null || !_appSettings.SuperInputEnabled || !_adsorptionActive)
            {
                CloseSuperInputWindow();
                return;
            }

            var target = _adsorptionService.ActiveTarget;
            if (target is null || target.RootHwnd == 0)
            {
                return;
            }

            EnsureSuperInputWindow();
            _superInputWindow?.AttachTarget(target.RootHwnd, _appSettings.SuperInputBottomOffset);
            _superInputWindow?.UpdateTargetGeometry(target.TargetRect);
            _superInputWindow?.Present();
        }

        private void EnsureSuperInputWindow()
        {
            if (_superInputWindow is not null || _appSettings is null)
            {
                return;
            }

            _superInputWindow = new SuperInputWindow(
                _appSettings,
                _themeService,
                _searchService,
                _notifications.IsValueCreated ? _notifications.Value : null,
                _localization);
            _superInputWindow.BoundsChanged += OnSuperInputBoundsChanged;
        }

        /// <summary>
        /// 通知服务是通知窗口几何的唯一持有方：这里只把浮窗当前矩形（物理像素）转成 DIP 推过去。
        /// 浮窗隐藏时收到 null，必须清空排除区，否则通知会被永久顶高。
        /// </summary>
        private void OnSuperInputBoundsChanged(Windows.Graphics.RectInt32? bounds)
        {
            if (!_notifications.IsValueCreated)
            {
                return;
            }

            var notification = _notifications.Value;
            if (bounds is not { } rect)
            {
                notification.SetExclusions(null);
                return;
            }

            var scale = GetWindowScale();
            if (scale <= 0)
            {
                scale = 1d;
            }

            notification.SetExclusions(new[]
            {
                new JunEcho.Services.Impl.NoticeRect(
                    rect.X / scale,
                    rect.Y / scale,
                    rect.Width / scale,
                    rect.Height / scale)
            });
        }

        private void CloseSuperInputWindow()
        {
            var window = _superInputWindow;
            _superInputWindow = null;
            if (window is not null)
            {
                window.BoundsChanged -= OnSuperInputBoundsChanged;
                window.Shutdown();
            }
        }

        /// <summary>向当前导航页询问是否允许离开；未实现守卫的页面直接放行。</summary>
        private async Task<bool> RequestLeaveAsync(Microsoft.UI.Xaml.Controls.Frame? frame)
        {
            if (_leaveApproved)
            {
                return true;
            }

            if (_leavePrompting || frame is null)
            {
                return false;
            }

            _leavePrompting = true;
            try
            {
                if (!await _navigation.RequestLeaveAsync(frame))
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
    }
}
