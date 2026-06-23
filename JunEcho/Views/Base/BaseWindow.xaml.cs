using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Services;
using JunEcho.Services.Impl;
using JunEcho.ViewModel.Base;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

using System;
using System.Threading.Tasks;

using Win32Library.Window;

using Windows.Foundation;

using WinUIEx;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace JunEcho.Views.Base
{
    /// <summary>
    /// An empty window that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class BaseWindow : Window
    {
        private readonly BaseWindowVM ViewModel = App.Current.Services.GetService<BaseWindowVM>();
        private readonly WindowAdsorptionService _adsorptionService;
        private bool _disposed;

        public BaseWindow()
        {
            InitializeComponent();

            _adsorptionService = new WindowAdsorptionService(this, AppWindow);
            _adsorptionService.VisibilityChanged += OnAdsorptionVisibilityChanged;

            ExtendsContentIntoTitleBar = true;

            WeakReferenceMessenger.Default.Register<WindowMessage<object>, string>(
                this, Token.WINDOWN, MessageListenerProc);

            SizeChanged += OnSizeChanged;

            // Intercept close → hide instead
            AppWindow.Closing += OnAppWindowClosing;

            WindowManager.Get(this).IsMinimizable = false;
            WindowManager.Get(this).IsMaximizable = false;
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
            // Hide instead of close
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

        /// <summary>Adsorption service requests visibility change — sync to VM.</summary>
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
