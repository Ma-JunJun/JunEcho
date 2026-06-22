using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Services;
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

            // 订阅关闭通知，不要真的关闭，而是隐藏
            AppWindow.Closing += OnAppWindowClosing;

            WindowManager.Get(this).IsMinimizable = false;
            WindowManager.Get(this).IsMaximizable = false;

            // 窗口样式：不可被聚焦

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
            // 不关闭窗口，而是隐藏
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

            // 自动吸附模式：宽度缩到阈值以下自动进入吸附状态
            if (ViewModel.AutoAdsorptionMode)
            {
                if (args.Size.Width <= ViewModel.AutoAdsorptionWidth)
                {
                    ViewModel.AdsorptionState = true;
                    return;
                }
            }
            ViewModel.AdsorptionState = false;
        }

        /// <summary>吸附服务请求改变窗口可见性，同步更新 VM</summary>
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
