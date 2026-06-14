using CommunityToolkit.Mvvm.Messaging;

using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using JunEcho.ViewModel.Pages;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace JunEcho.Views.Pages
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private readonly MainPageVM ViewModel = new();

        public MainPage()
        {
            InitializeComponent();

            // 导航状态变更消息
            WeakReferenceMessenger.Default.Register<NavigationMessage<object>, string>(
                this, Token.WINDOWN, (r, m) =>
                {
                    // 预留：根据 PageTag 切换到对应页面
                });

            // 源生成器显式注册
            WeakReferenceMessenger.Default.RegisterAll(this);

            // 导航面板 Footer 区域自动展开/收起
            mainNavigation.DisplayModeChanged += OnNavigationDisplayModeChanged;
        }

        private void OnNavigationDisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
        {
            ViewModel.UpdateFooterPanelVisibility(
                sender.PaneDisplayMode == NavigationViewPaneDisplayMode.Left);
        }

        private void OnNavigationPaneOpening(NavigationView sender, object args)
        {
            ViewModel.UpdateFooterPanelVisibility(true);
        }

        private void OnNavigationPaneClosing(NavigationView sender, NavigationViewPaneClosingEventArgs args)
        {
            ViewModel.UpdateFooterPanelVisibility(false);
        }
    }
}
