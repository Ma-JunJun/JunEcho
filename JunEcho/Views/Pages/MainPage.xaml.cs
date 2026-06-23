using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Model.Entities.Navigation;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Services;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System;
using System.Diagnostics;
using System.Linq;

using WinUIEx.Messaging;

namespace JunEcho.Views.Pages
{
    public sealed partial class MainPage : Page
    {
        private readonly MainPageVM ViewModel = App.Current.Services.GetService<MainPageVM>();
        private readonly INavigationService _navigation = App.Current.Services.GetService<INavigationService>();

        public MainPage()
        {
            InitializeComponent();

            WeakReferenceMessenger.Default.Register<NavigationMessage<object>, string>(
                this, Token.NAVIGATION, MessageListenerProc);

            mainNavigation.DisplayModeChanged += OnNavigationDisplayModeChanged;
            mainNavigation.SelectionChanged += MainNavigation_SelectionChanged;

            this.Loaded += MainPage_Loaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            WeakReferenceMessenger.Default.Send(
                new NavigationMessage<object>(PageTag.CUSTOM), Token.NAVIGATION);
            mainNavigation.SelectedItem = ViewModel.NavigationContentList[0];
        }

        private void MainNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (sender.SelectedItem is NavigationItem item)
            {
                _navigation.NavigateTo(mainNavigationFrame, item.TagName ?? "");
            }
        }

        private void MessageListenerProc(object recipient, NavigationMessage<object> message)
        {
            var tagName = message.pageTage switch
            {
                PageTag.CUSTOM    => "custom",
                PageTag.EMOJI     => "emoji",
                PageTag.FILE      => "file",
                PageTag.VIDEO     => "video",
                PageTag.PHOTO     => "photo",
                PageTag.TRANSLATE => "translate",
                _                 => "custom",
            };

            DispatcherQueue.TryEnqueue(() =>
            {
                _navigation.NavigateTo(mainNavigationFrame, tagName);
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
