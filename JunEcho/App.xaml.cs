using JunEcho.ViewModel.Base;
using JunEcho.ViewModel.Pages;
using JunEcho.Services;
using JunEcho.Services.Impl;
using JunEcho.Theming;
using JunEcho.Views.Base;

using CommonModel.Theming;
using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

using SqlClient;

using System;
using System.Diagnostics;

using Win32Library.Window;

using WinUIEx;
using Microsoft.UI.Dispatching;

namespace JunEcho
{
    public partial class App : Application
    {

        public new static App Current => (App)Application.Current;
        public IServiceProvider  Services { get; }
        private BaseWindow? _window;

        public App()
        {
            Services = BuilderServices;
            InitializeComponent();

        }


        private static IServiceProvider BuilderServices
        {
            get
            {
                var services = new ServiceCollection();
                // Infrastructure
                services.AddSingleton<SqliteHelper>();
                services.AddSingleton<DispatcherQueue>(DispatcherQueue.GetForCurrentThread());
                services.AddSingleton<IAdsorptionSettings, AdsorptionSettings>();
                services.AddTransient<IDispatcherService, DispatcherService>();
                // Theming
                services.AddSingleton<IThemeSettingsStore>(_ => new JsonThemeSettingsStore());
                services.AddSingleton<IThemeProfileExchange, JsonThemeProfileExchange>();
                services.AddSingleton<IThemeBackgroundLibrary, ThemeBackgroundLibrary>();
                services.AddSingleton<IThemeService, ThemeService>();
                services.AddSingleton<IFontCatalogService, DirectWriteFontCatalogService>();
                services.AddSingleton<CommonModel.Settings.IAppSettingsService, CommonModel.Settings.JsonAppSettingsService>();
                // Services
                services.AddSingleton<INavigationService, NavigationService>();
                services.AddSingleton<IWindowAdsorptionService, WindowAdsorptionService>();
                services.AddSingleton<INotificationService, NotificationService>();
                services.AddTransient<IScriptService, ScriptService>();
                services.AddSingleton<IScriptSearchService, ScriptSearchService>();
                services.AddTransient<IEmojiService, EmojiService>();
                // ViewModels
                services.AddSingleton<BaseWindowVM>();
                services.AddTransient<MainPageVM>();
                services.AddTransient<ScriptPageVM>();
                services.AddTransient<EmojiPageVM>();
                return services.BuildServiceProvider();
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            _window = new BaseWindow();

            // 托盘“设置”：窗口已由外壳显示并置前，这里只负责导航到设置页。
            _window.SettingsRequested += (_, _) =>
            {
                WeakReferenceMessenger.Default.Send(
                    new NavigationMessage<object>(PageTag.SETTINGS),
                    Token.NAVIGATION);
            };

            // 启动时先把持久化的吸附黑白名单交给吸附服务，再挂接窗口。
            var appSettings = Services.GetRequiredService<CommonModel.Settings.IAppSettingsService>();
            var adsorptionService = Services.GetService<IWindowAdsorptionService>();
            adsorptionService?.SetFilterPatterns(
                appSettings.AdsorptionWhitelist,
                appSettings.AdsorptionBlacklist);
            adsorptionService?.Attach(_window, _window.AppWindow);

            // Load persisted skin and connect the theme engine to the window.
            var theme = Services.GetService<IThemeService>()!;
            theme.Load();
            ThemeRuntimeHost.Attach(_window, theme);

            _window.Activate();

            // 退出路径：通知窗口在进程结束前统一收尾（停计时器再关窗，内部幂等）。
            _window.Closed += (_, _) =>
            {
                if (Services.GetService<INotificationService>() is JunEcho.Services.Impl.NotificationService notifications)
                {
                    notifications.Shutdown();
                }
            };
        }

    }

}