using CommunityToolkit.Mvvm.Messaging;

using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using JunEcho.ViewModel.Pages;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System;
using System.Diagnostics;
using CommonModel.Common.Enums;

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
            WeakReferenceMessenger.Default.Register<NavigationMessage<object>,string>(
                this,Token.NAVIGATION, MessageListenerProc);

            // 导航面板 Footer 区域自动展开/收起
            mainNavigation.DisplayModeChanged += OnNavigationDisplayModeChanged;
            mainNavigation.SelectionChanged += MainNavigation_SelectionChanged;

            this.Loaded += MainPage_Loaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            WeakReferenceMessenger.Default.Send(new NavigationMessage<object>(PageTag.CUSTOM),Token.NAVIGATION);
        }

        private void MainNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
        }

        private void MessageListenerProc(object recipient, NavigationMessage<object> message)
        {
            switch (message.pageTage) 
            {
                case PageTag.CUSTOM:
                    {
                        mainNavigationFrame.Navigate( typeof(ScriptPage));
                        break;
                    }
                case PageTag.EMOJI:
                    {
                        break;
                    }
   
                    default : {
                        mainNavigationFrame.Navigate(typeof(ScriptPage));
                        break;
                    } 
            }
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
