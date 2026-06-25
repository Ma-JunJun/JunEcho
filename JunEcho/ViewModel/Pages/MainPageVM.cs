using CommunityToolkit.Mvvm.ComponentModel;

using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Model.Entities.Navigation;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System.Collections.ObjectModel;
using System.Linq;

namespace JunEcho.ViewModel.Pages
{
    internal partial class MainPageVM : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationContentList = [];

        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> _navigationFooterList = [];

        public MainPageVM()
        {
            var data = GetNavigationItems();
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

        private static BaseNavigationItem[] GetNavigationItems()
        {
            return new BaseNavigationItem[]
            {
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "话术", TagName = "custom",    Icon = NavigationIcon.Message,      IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "表情", TagName = "emoji",     Icon = NavigationIcon.Emoji,        IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "文件", TagName = "file",      Icon = NavigationIcon.OpenFile,     IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "视频", TagName = "video",     Icon = NavigationIcon.Video,        IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "图片", TagName = "photo",     Icon = NavigationIcon.BrowsePhotos, IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "翻译", TagName = "translate", Icon = NavigationIcon.Scan,         IsVisible = true },
            };
        }

        public void UpdateFooterPanelVisibility(bool isExpanded)
        {
            var items = NavigationFooterList
                .Where(item => item.NavType == NavigationItemTypes.Custom)
                .ToList();

            foreach (var item in items)
            {
                NavigationFooterList.Remove(item);
                item.IsVisible = isExpanded;
                NavigationFooterList.Add(item);
            }
        }
    }
}
