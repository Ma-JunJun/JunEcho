using CommonModel.Common.Enums;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using CommonModel.Common.Messages;
using JunEcho.ViewModel;
using JunEcho.ViewModel.Pages;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System;
using System.Diagnostics;
using System.Linq;
// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace JunEcho.Views.Pages
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private readonly MainPageVM vm = new();
        public MainPage()
        {
            InitializeComponent();
            DataContext = vm;
            RegisterNavigationMessage();
            WeakReferenceMessenger.Default.Send(new NavigationMessage<string>(PageTag.CUSTOM), Token.NAVIGATION);
            mainNavigation.DisplayModeChanged += MainNavigation_DisplayModeChanged;
            mainNavigation.PaneClosing += MainNavigation_PaneClosing;
            mainNavigation.PaneOpening += MainNavigation_PaneOpening;
        }

        private void MainNavigation_PaneOpening(NavigationView sender, object args)
        {
            OpenNavigationFooterPaenl_CustomItem();
        }

        private void MainNavigation_PaneClosing(NavigationView sender, NavigationViewPaneClosingEventArgs args)
        {
            CloseNavigationFooterPaenl_CustomItem();
        }

        private void MainNavigation_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
        {

            if (args.DisplayMode == NavigationViewDisplayMode.Expanded)
            {
                OpenNavigationFooterPaenl_CustomItem();
            }
            else
            {
                CloseNavigationFooterPaenl_CustomItem();
            }
        }

        private void OpenNavigationFooterPaenl_CustomItem()
        {
            // 收集需要调整的项
            var itemsToProcess = vm.NavigationFooterList
                .Where(item => item.navType == NavigationItemTypes.Custom)
                .ToList();

            foreach (var item in itemsToProcess)
            {
                vm.NavigationFooterList.Remove(item);
                item.visibility = Visibility.Visible;
                vm.NavigationFooterList.Add(item);
            }
        }
        private void CloseNavigationFooterPaenl_CustomItem()
        {
            var itemsToProcess = vm.NavigationFooterList
                  .Where(item => item.navType == (NavigationItemTypes.Custom | NavigationItemTypes.Footer))
                  .ToList();

            foreach (var item in itemsToProcess)
            {
                vm.NavigationFooterList.Remove(item);
                item.visibility = Visibility.Collapsed;
                vm.NavigationFooterList.Add(item);
            }
        }

        private Boolean RegisterNavigationMessage()
        {
            try
            {
                WeakReferenceMessenger.Default.Register<NavigationMessage<object>, string>(this, Token.NAVIGATION, (r, m) =>
                {
                    //var pageof = m.pageTage switch
                    //{
                    //    PageTag.USER => typeof(UserPage),
                    //    PageTag.EMOJI => typeof(EmojiPage),
                    //    PageTag.FILE => typeof(FilePage),
                    //    PageTag.SETTINGS => typeof(SettingsPage),
                    //    _ => typeof(UserPage)
                    //};
                    //bool v = this.DispatcherQueue.TryEnqueue(() =>
                    //    {
                    //        this.Frame.Navigate(pageof);
                    //    });
                });

                return true;
            }
            catch (Exception ex)
            {
                Debug.Print(ex.Message);
                return false;
            }
        }
    }
}
