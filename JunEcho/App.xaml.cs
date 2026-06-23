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

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace JunEcho
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {

        public new static App Current => (App)Application.Current;
        public IServiceProvider  Services { get; }
        private Window? _window;
        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            Services = BuilderServices();
            InitializeComponent();
            
        }




        private static IServiceProvider BuilderServices()
        {
            var services = new ServiceCollection();
            // Services
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddTransient<MenuService>();
            services.AddTransient<ScriptService>();
            // ViewModels
            services.AddTransient<BaseWindowVM>();
            services.AddTransient<MainPageVM>();
            services.AddTransient<ScriptPageVM>();
            return services.BuildServiceProvider();
        }

        /// <summary>
        /// Invoked when the application is launched.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            _window = new BaseWindow();
            _window.Activate();
        }

    }

}

