using CommunityToolkit.Mvvm.ComponentModel;

using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation;
using JunEcho.Services;
using JunEcho.Services.Impl;

using Microsoft.UI.Xaml;

using System.Collections.ObjectModel;
using System.Linq;

namespace JunEcho.ViewModel.Pages
{
    internal partial class MainPageVM : ObservableObject
    {
        private readonly MenuService _menuService;

        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationContentList = [];

        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationFooterList = [];

        public MainPageVM(MenuService menuService)
        {
            _menuService = menuService;
            var data = _menuService.GetUserNavigation();
            foreach (var item in data)
            {
                switch (item.NavType)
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
        /// Toggle visibility of Custom-type items in the Footer area based on pane state.
        /// </summary>
        public void UpdateFooterPanelVisibility(bool isExpanded)
        {
            var targetVisibility = isExpanded ? Visibility.Visible : Visibility.Collapsed;

            var items = NavigationFooterList
                .Where(item => item.NavType == NavigationItemTypes.Custom)
                .ToList();

            foreach (var item in items)
            {
                NavigationFooterList.Remove(item);
                item.Visibility = targetVisibility;
                NavigationFooterList.Add(item);
            }
        }
    }
}

