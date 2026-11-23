using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using CommonModel.Entities.Navigation.Impl;
using JunEcho.Navigation;
using JunEcho.Services;
using JunEcho.Threading;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System.Diagnostics;
using JunEcho.Views.Base;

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
            this.Unloaded += MainPage_Unloaded; 
        }


        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            mainNavigation.DisplayModeChanged -= OnNavigationDisplayModeChanged;
            mainNavigation.SelectionChanged -= MainNavigation_SelectionChanged;
            mainNavigation.PaneOpening -= OnNavigationPaneOpening;
            mainNavigation.PaneClosing -= OnNavigationPaneClosing;
            this.Loaded -= MainPage_Loaded;
            this.Unloaded -= MainPage_Unloaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel.NavigationContentList.Count > 0)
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
            UiThread.TryInvoke(DispatcherQueue, () =>
            {
                _navigation.NavigateTo(mainNavigationFrame, message.pageTage);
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

        private void mainNavigation_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            if(args.IsSettingsInvoked)
            {
                // 设置页仍由内置齿轮入口触发，但类型与路由一律取登记表，不写字面量。
                _navigation.NavigateTo(mainNavigationFrame, PageCatalog.Get(PageTag.SETTINGS).RouteId);
            }
        }
    }
}


