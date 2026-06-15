using CommunityToolkit.Mvvm.ComponentModel;

using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation;
using JunEcho.Services;

using Microsoft.UI.Xaml;

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml.Controls;

namespace JunEcho.ViewModel.Pages
{
    internal partial class MainPageVM : ObservableObject
    {
        private readonly MenuService _menuService = new();
        
        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationContentList = [];

        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationFooterList = [];

        public MainPageVM()
        {
            List<BaseNavigationItem> data = _menuService.GetUserNavigation();
            foreach (var item in data)
            {
                switch (item.navType)
                {
                    case NavigationItemTypes.Content:
                        _navigationContentList.Add(item);
                        break;
                    case NavigationItemTypes.Footer:
                        _navigationFooterList.Add(item);
                        break;
                    case NavigationItemTypes.Custom:
                        NavigationFooterList.Add(item);
                        break;
                }
            }
        }

        /// <summary>
        /// 根据导航面板展开/收起状态，切换 Footer 中 Custom 类型项的可见性。
        /// </summary>
        public void UpdateFooterPanelVisibility(bool isExpanded)
        {
            var targetType = isExpanded
                ? NavigationItemTypes.Custom
                : NavigationItemTypes.Custom | NavigationItemTypes.Footer;

            var targetVisibility = isExpanded ? Visibility.Visible : Visibility.Collapsed;

            var items = NavigationFooterList
                .Where(item => item.navType == targetType)
                .ToList();

            foreach (var item in items)
            {
                NavigationFooterList.Remove(item);
                item.visibility = targetVisibility;
                NavigationFooterList.Add(item);
            }
        }
    }
}
