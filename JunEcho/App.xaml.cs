using JunEcho.Localization;
using JunEcho.Navigation;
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
using System.Linq;

using Win32Library.Window;

using WinUIEx;
using Microsoft.UI.Dispatching;

namespace JunEcho
{
    public partial class App : Application
    {

        public new static App Current => (App)Application.Current;

        // 容器与 App 实例同生命周期：每个 App 只构建一次容器，不复用上一个实例的容器。
        public IServiceProvider Services { get; }
        private BaseWindow? _window;
        private CommonModel.Settings.IAppSettingsService? _appSettings;

        public App()
        {
            Services = BuildServices();

            // 启动期校验登记表：只探测注册关系，不提前构造通知等延迟服务。
            var serviceProbe = Services.GetService<IServiceProviderIsService>()
                ?? throw new InvalidOperationException(
                    "容器未提供 IServiceProviderIsService，无法在不实例化服务的前提下校验页面构造参数。");
            PageRegistrar.Validate(type => serviceProbe.IsService(type));

            // 启动期预热：在 UI 线程首次解析调度器，锁定队列并让“无调度器”在启动时就失败。
            _ = Services.GetRequiredService<DispatcherQueue>();

            // 语言覆盖必须在任何页面/窗口 XAML 解析前设置；PageCatalog 只存资源 key，不在此阶段查文案。
            Services.GetRequiredService<ILocalizationService>().ApplyStartupLanguage();

            InitializeComponent();
        }

        private static IServiceProvider BuildServices()
        {
            var services = new ServiceCollection();
            // Infrastructure
            services.AddSingleton<SqliteHelper>();

            // 调度器在解析时才取：构建容器不要求调用方处于 UI 线程，取不到时明确失败而不是注册 null。
            services.AddSingleton<DispatcherQueue>(_ => DispatcherQueue.GetForCurrentThread()
                ?? throw new InvalidOperationException(
                    "解析 DispatcherQueue 时当前线程没有调度器：请从 UI 线程解析该服务。"));

            services.AddSingleton<IAdsorptionSettings, AdsorptionSettings>();
            // Theming
            services.AddSingleton<IThemeSettingsStore>(_ => new JsonThemeSettingsStore());
            services.AddSingleton<IThemeProfileExchange, JsonThemeProfileExchange>();
            services.AddSingleton<IThemeBackgroundLibrary, ThemeBackgroundLibrary>();
            services.AddSingleton<IThemeService, ThemeService>();
            services.AddSingleton<IFontCatalogService, DirectWriteFontCatalogService>();
            services.AddSingleton<CommonModel.Settings.IAppSettingsService, CommonModel.Settings.JsonAppSettingsService>();
            services.AddSingleton<ILocalizationService, LocalizationService>();
            // Services
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IWindowAdsorptionService, WindowAdsorptionService>();

            // 通知服务延迟创建：退出时只在它曾被真正使用过的情况下才收尾，不为关停凭空造一个实例。
            services.AddSingleton<Lazy<INotificationService>>(provider => new Lazy<INotificationService>(
                () => new NotificationService(
                    provider.GetRequiredService<DispatcherQueue>(),
                    provider.GetRequiredService<ILocalizationService>(),
                    provider.GetService<IThemeService>())));
            services.AddSingleton<INotificationService>(provider =>
                provider.GetRequiredService<Lazy<INotificationService>>().Value);

            services.AddTransient<IScriptService, ScriptService>();
            services.AddSingleton<IScriptSearchService, ScriptSearchService>();
            services.AddTransient<IEmojiService, EmojiService>();
            // ViewModels
            services.AddTransient<BaseWindowVM>();
            // MainPageVM 不属于页面登记（它承载导航壳），单独注册，不能进入下面的循环。
            services.AddTransient<MainPageVM>();

            // 外壳窗口按需构造：依赖全部由容器解析，不再在窗口内部回查容器。
            services.AddTransient<BaseWindow>();

            // 页面 ViewModel 统一由页面清单派生；新增页面只改 PageCatalog，不再写类型字面量。
            foreach (var viewModelType in PageCatalog.All.Select(page => page.ViewModelType).Distinct())
            {
                services.AddTransient(viewModelType);
            }

            // 登记缺失/冲突在构建容器前直接失败，不带着残缺清单进入运行期。
            PageCatalog.Validate();

            return services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            _window = Services.GetRequiredService<BaseWindow>();

            // 托盘“设置”：窗口已由外壳显示并置前，这里只负责导航到设置页。
            _window.SettingsRequested += (_, _) =>
            {
                WeakReferenceMessenger.Default.Send(
                    new NavigationMessage<object>(PageTag.SETTINGS),
                    Token.NAVIGATION);
            };

            // 启动时先把持久化的吸附黑白名单交给吸附服务，再挂接窗口。
            _appSettings = Services.GetRequiredService<CommonModel.Settings.IAppSettingsService>();
            var adsorptionService = Services.GetService<IWindowAdsorptionService>();
            adsorptionService?.SetFilterPatterns(
                _appSettings.AdsorptionWhitelist,
                _appSettings.AdsorptionBlacklist);
            adsorptionService?.Attach(_window, _window.AppWindow);

            // Load persisted skin and connect the theme engine to the window.
            var theme = Services.GetService<IThemeService>()!;
            theme.Load();
            ThemeRuntimeHost.Attach(_window, theme);

            _window.Activate();

            // 退出路径：先把设置落盘，再收尾通知窗口。保存失败不得跳过后面的关停。
            _window.Closed += (_, _) =>
            {
                try
                {
                    _appSettings?.Save();
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"[settings] 退出时保存失败（{ex.GetType().Name}）：{ex.Message}");
                }
                finally
                {
                    // 通知窗口在进程结束前统一收尾（停计时器再关窗，内部幂等）；
                    // 只收尾已真正创建过的实例，从未用过就不该在退出时凭空创建。
                    var notifications = Services.GetService<Lazy<INotificationService>>();
                    if (notifications is { IsValueCreated: true })
                    {
                        notifications.Value.Shutdown();
                    }
                }
            };
        }

    }

}