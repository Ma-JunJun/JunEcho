using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;
using CommonModel.Theming;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.ViewModel.Base;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

using System;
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

            WindowManager.Get(this).IsMinimizable = false;
            WindowManager.Get(this).IsMaximizable = false;

            // 窗口外壳消费主题契约：WinUI 侧内容由主模块 ThemeRuntimeHost 应用，
            // 这里只负责 Win32 侧外观（不透明度/DWM 背板/圆角/标题栏明暗）。
            _themeService = App.Current.Services.GetService<IThemeService>();
            if (_themeService is not null)
            {
                _themeService.ThemeChanged += OnThemeChanged;
            }

            windowBackgroundHost.Loaded += OnWindowBackgroundHostLoaded;
            Closed += OnWindowClosed;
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
        }

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            // 主模块的 ThemeRuntimeHost 同步应用内容层样式；排到 UI 队列末尾再应用 Win32 外壳，
            // 保证窗口级设置最终生效，不被内容层覆盖。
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

            _windowAppearance.SetWindowOpacity(hwnd, style.Opacity);
            _windowAppearance.SetImmersiveDarkMode(hwnd, darkMode);
            _windowAppearance.SetWindowCornerPreference(hwnd, style.CornerRadius);
            _windowAppearance.ApplyBackdrop(hwnd, style.Surface, style.BackgroundColor, darkMode);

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

        private static SolidColorBrush? CreateBrush(string? hex)
        {
            if (!ThemeColor.TryParse(hex, out var argb))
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
            if (_themeService is not null)
            {
                _themeService.ThemeChanged -= OnThemeChanged;
            }
            _adsorptionService.VisibilityChanged -= OnAdsorptionVisibilityChanged;
        }

        private void MessageListenerProc(object recipient, WindowMessage<object> message)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                switch (message.action)
                {
                    case WindowEventType.SHOW:
                        AppWindow.Show(true);
                        ViewModel.IsVisiblity = true;
                        break;

                    case WindowEventType.HIDE:
                        AppWindow.Hide();
                        ViewModel.IsVisiblity = false;
                        break;

                    case WindowEventType.CLOASE:
                        _disposed = true;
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

        private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (!_disposed)
            {
                args.Cancel = true;
                sender.Hide();
                ViewModel.IsVisiblity = false;
            }
        }

        private void OnSizeChanged(object sender, WindowSizeChangedEventArgs args)
        {
            _adsorptionService.UpdateWindowRect();

            if (ViewModel.AutoAdsorptionMode)
            {
                if (args.Size.Width <= ViewModel.AutoAdsorptionWidth)
                {
                    ViewModel.SetAdsorptionStateCommand.Execute(true);
                    return;
                }
            }
            ViewModel.SetAdsorptionStateCommand.Execute(false);
        }

        private void OnAdsorptionVisibilityChanged(bool visible)
        {
            if (visible)
            {
                AppWindow.Show(true);
            }
            else
            {
                AppWindow.Hide();
            }
            ViewModel.IsVisiblity = visible;
        }
    }
}
