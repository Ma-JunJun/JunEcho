using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Navigation;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using CommonModel.Entities.Navigation.Impl;
using JunEcho.Localization;
using JunEcho.Navigation;
using JunEcho.Services;
using JunEcho.Threading;
using JunEcho.ViewModel.Pages;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using JunEcho.Views.Base;

namespace JunEcho.Views.Pages
{
    public sealed partial class MainPage : Page
    {
        private readonly MainPageVM ViewModel;
        private readonly INavigationService _navigation;
        private readonly ILocalizationService _localization;
        private object? _currentItem;
        private bool _navigating;
        private bool _suppressSelectionChanged;
        private bool _navigationEventsHooked;
        private bool _messengerRegistered;
        private bool _firstLoaded;

        // 页面只由外壳创建，构造参数含内部类型，因此不公开。
        internal MainPage(MainPageVM viewModel, INavigationService navigation, ILocalizationService localization)
        {
            // 先赋值再 InitializeComponent：x:Bind 首绑发生在 InitializeComponent 内。
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));

            InitializeComponent();

            this.Loaded += MainPage_Loaded;
            this.Unloaded += MainPage_Unloaded;
        }

        /// <summary>内置齿轮项由 WinUI 生成，不经过 PageCatalog；按当前语言覆盖显示文本。</summary>
        private void LocalizeSettingsItem()
        {
            if (mainNavigation.SettingsItem is NavigationViewItem settingsItem)
            {
                settingsItem.Content = _localization.Get("Nav_Settings");
            }
        }

        /// <summary>供外壳在隐藏/关闭前询问当前页面是否允许离开。</summary>
        internal Frame NavigationFrame => mainNavigationFrame;

        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            UnhookNavigationEvents();

            // 静态信使持有页面引用，卸载必须退订，避免重复注册与内存滞留。
            if (_messengerRegistered)
            {
                _messengerRegistered = false;
                WeakReferenceMessenger.Default.UnregisterAll(this);
            }
        }

        /// <summary>Loaded/Unloaded 成对挂接导航事件，允许页面被重新放回宿主后再次恢复。</summary>
        private void HookNavigationEvents()
        {
            if (_navigationEventsHooked)
            {
                return;
            }

            _navigationEventsHooked = true;
            mainNavigation.DisplayModeChanged += OnNavigationDisplayModeChanged;
            mainNavigation.SelectionChanged += MainNavigation_SelectionChanged;
        }

        private void UnhookNavigationEvents()
        {
            if (!_navigationEventsHooked)
            {
                return;
            }

            _navigationEventsHooked = false;
            mainNavigation.DisplayModeChanged -= OnNavigationDisplayModeChanged;
            mainNavigation.SelectionChanged -= MainNavigation_SelectionChanged;
        }

        /// <summary>信使随 Loaded/Unloaded 成对挂接，静态信使不再长期持有页面。</summary>
        private void RegisterMessenger()
        {
            if (_messengerRegistered)
            {
                return;
            }

            _messengerRegistered = true;
            WeakReferenceMessenger.Default.Register<NavigationMessage<object>, string>(
                this, Token.NAVIGATION, MessageListenerProc);
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            HookNavigationEvents();
            RegisterMessenger();
            LocalizeSettingsItem();

            // 只在首次加载时选中首项；后续重新 Loaded 不把用户从设置页踢回。
            if (_firstLoaded)
            {
                return;
            }

            _firstLoaded = true;
            if (ViewModel.NavigationContentList.Count > 0)
                mainNavigation.SelectedItem = ViewModel.NavigationContentList[0];
        }

        private async void MainNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (_suppressSelectionChanged)
            {
                return;
            }

            if (sender.SelectedItem is not NavigationItem item)
            {
                return;
            }

            await NavigateAsync(item.TagName ?? string.Empty, item);
        }

        private void MessageListenerProc(object recipient, NavigationMessage<object> message)
        {
            UiThread.TryInvoke(DispatcherQueue, async () =>
            {
                try
                {
                    await NavigateAsync(
                        PageCatalog.Get(message.pageTage).RouteId,
                        mainNavigation.SettingsItem);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[navigation] 信使导航失败：{ex.GetType().Name}：{ex.Message}");
                    ApplySelection(_currentItem);
                }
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

        private async void mainNavigation_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            if (!args.IsSettingsInvoked)
            {
                return;
            }

            // 设置页仍由内置齿轮入口触发，但类型与路由一律取登记表，不写字面量。
            await NavigateAsync(
                PageCatalog.Get(PageTag.SETTINGS).RouteId,
                sender.SettingsItem);
        }

        /// <summary>
        /// 一次导航请求：忙时不覆盖在途请求，失败时把选中项恢复到上一次成功的项。
        /// </summary>
        private async Task NavigateAsync(string routeId, object? item)
        {
            // 忙时不覆盖在途请求：只有拿到具体项时才回退选中项，item 为空不碰当前选择。
            if (_navigating)
            {
                if (item is not null)
                {
                    ApplySelection(_currentItem);
                }

                return;
            }

            // 重复触发同一入口（例如连续点托盘“设置”）不重建页面。
            if (item is not null && ReferenceEquals(_currentItem, item))
            {
                ApplySelection(item);
                return;
            }

            _navigating = true;
            try
            {
                var result = await _navigation.NavigateTo(mainNavigationFrame, routeId);
                if (result == PageNavigationResult.Succeeded)
                {
                    // item 为空（例如内置设置项尚未生成）时不覆盖当前项与选中项。
                    if (item is not null)
                    {
                        _currentItem = item;
                        ApplySelection(item);
                    }

                    return;
                }

                if (item is not null)
                {
                    ApplySelection(_currentItem);
                }
            }
            finally
            {
                _navigating = false;
            }
        }

        /// <summary>程序化改选中项时压住 SelectionChanged，避免回退本身触发第二次导航。</summary>
        private void ApplySelection(object? item)
        {
            if (ReferenceEquals(mainNavigation.SelectedItem, item))
            {
                return;
            }

            _suppressSelectionChanged = true;
            try
            {
                mainNavigation.SelectedItem = item;
            }
            finally
            {
                _suppressSelectionChanged = false;
            }
        }
    }
}
