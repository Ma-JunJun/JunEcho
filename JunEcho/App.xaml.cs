using JunEcho.ViewModel.Base;
using JunEcho.ViewModel.Pages;
using JunEcho.Services;
using JunEcho.Services.Impl;
using JunEcho.Views.Base;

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
        private Window? _window;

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
                // Services
                services.AddSingleton<INavigationService, NavigationService>();
                services.AddSingleton<IWindowAdsorptionService, WindowAdsorptionService>();
                services.AddTransient<IScriptService, ScriptService>();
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

            // Attach the global adsorption service at app startup
            Services.GetService<IWindowAdsorptionService>()?.Attach(_window, _window.AppWindow);

            _window.Activate();
        }

    }

}