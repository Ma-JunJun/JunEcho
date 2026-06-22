using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Model.Entities.Navigation;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System;
using System.Diagnostics;
using System.Linq;

using WinUIEx.Messaging;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace JunEcho.Views.Pages
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private readonly MainPageVM ViewModel = App.Current.Services.GetService<MainPageVM>();

        public MainPage()
        {
            InitializeComponent();

            // 导航状态变更消息
            WeakReferenceMessenger.Default.Register<NavigationMessage<object>, string>(
                this, Token.NAVIGATION, MessageListenerProc);

            // 导航面板 Footer 区域自动展开/收起
            mainNavigation.DisplayModeChanged += OnNavigationDisplayModeChanged;
            mainNavigation.SelectionChanged += MainNavigation_SelectionChanged;

            this.Loaded += MainPage_Loaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            WeakReferenceMessenger.Default.Send(new NavigationMessage<object>(PageTag.CUSTOM), Token.NAVIGATION);
            mainNavigation.SelectedItem = ViewModel.NavigationContentList[0];
        }

        private void MainNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (sender.SelectedItem is NavigationItem item)
            {
                // 使用 item
                switch (item.tagName)
                {
                    case "file":
                        {
                            mainNavigationFrame.Navigate(typeof(FilePage)); break;
                        }
                    case "custom":
                        {
                            mainNavigationFrame.Navigate(typeof(ScriptPage)); break;
                        }
                    case "emoji":
                        {
                            mainNavigationFrame.Navigate(typeof(EmojiPage)); break;
                        }
                    case "video":
                        {
                            mainNavigationFrame.Navigate(typeof(VideoPage)); break;
                        }
                    case "photo":
                        {
                            mainNavigationFrame.Navigate(typeof(PhotoPage)); break;
                        }
                    case "translate":
                        {
                            mainNavigationFrame.Navigate(typeof(TranslatePage)); break;
                        }
                }
            }
        }
      

        private void MessageListenerProc(object recipient, NavigationMessage<object> message)
        {
            switch (message.pageTage)
            {
                case PageTag.CUSTOM:
                    {
                        NavigationTo(typeof(ScriptPage));
                        break;
                    }
                case PageTag.EMOJI:
                    {
                        NavigationTo(typeof(EmojiPage));
                        break;
                    }
                case PageTag.FILE:
                    {
                        NavigationTo(typeof(FilePage));
                        break;
                    }
                case PageTag.VIDEO:
                    {
                        NavigationTo(typeof(VideoPage));
                        break;
                    }
                case PageTag.PHOTO:
                    {
                        NavigationTo(typeof(PhotoPage));
                        break;
                    }
                default:
                    {
                        mainNavigationFrame.Navigate(typeof(ScriptPage));
                        break;
                    }
            }
        }


        private void NavigationTo(object page)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                mainNavigationFrame.Navigate((Type)page);
            });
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
