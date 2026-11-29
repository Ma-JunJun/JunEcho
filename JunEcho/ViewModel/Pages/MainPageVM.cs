using CommunityToolkit.Mvvm.ComponentModel;

using CommonModel.Common.Enums;
using CommonModel.Entities.Navigation;
using CommonModel.Entities.Navigation.Impl;

using JunEcho.Localization;
using JunEcho.Navigation;

using System;
using System.Collections.ObjectModel;

namespace JunEcho.ViewModel.Pages
{
    public partial class MainPageVM : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationContentList = [];

        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationFooterList = [];

        public MainPageVM(ILocalizationService localization)
        {
            ArgumentNullException.ThrowIfNull(localization);

            // 导航项一律由 PageCatalog 派生：标题、路由 id、图标、分组全部取描述符，不在这里写页面字面量。
            // 标题只存资源 key，在这里按当前生效语言解析。
            foreach (var page in PageCatalog.NavigationItems)
            {
                var item = new NavigationItem
                {
                    NavType = page.Slot == PageSlot.Footer
                        ? NavigationItemTypes.Footer
                        : NavigationItemTypes.Content,
                    DisplayName = localization.Get(page.TitleKey),
                    TagName = page.RouteId,
                    Icon = page.Icon,
                    IsVisible = true,
                };

                if (item.NavType == NavigationItemTypes.Footer)
                {
                    NavigationFooterList.Add(item);
                }
                else
                {
                    NavigationContentList.Add(item);
                }
            }
        }

        public void UpdateFooterPanelVisibility(bool isExpanded)
        {
            foreach (var item in NavigationFooterList)
            {
                if (item.NavType == NavigationItemTypes.Custom)
                    item.IsVisible = isExpanded;
            }
        }
    }
}
