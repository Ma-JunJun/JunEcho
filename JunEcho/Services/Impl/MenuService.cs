using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Model.Entities.Navigation;
using JunEcho.Services;

using System.Collections.Generic;

namespace JunEcho.Services.Impl
{
    internal class MenuService : IMenuService
    {
        public IReadOnlyList<BaseNavigationItem> GetUserNavigation()
        {
            return new List<BaseNavigationItem>
            {
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "话术", TagName = "custom",    Icon = NavigationIcon.Message,      IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "表情", TagName = "emoji",     Icon = NavigationIcon.Emoji,        IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "文件", TagName = "file",      Icon = NavigationIcon.OpenFile,     IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "视频", TagName = "video",     Icon = NavigationIcon.Video,        IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "图片", TagName = "photo",     Icon = NavigationIcon.BrowsePhotos, IsVisible = true },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "翻译", TagName = "translate", Icon = NavigationIcon.Scan,         IsVisible = true },
            };
        }
    }
}
