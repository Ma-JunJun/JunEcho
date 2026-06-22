using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Model.Entities;
using JunEcho.Model.Entities.Navigation;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System.Collections.Generic;
namespace JunEcho.Services
{
    internal class MenuService
    {
        public  List<BaseNavigationItem> GetUserNavigation()
        {
            User user = new()
            {
                userAvatar = new System.Uri("ms-appx:///Assets/icon/appicon.jpg"),
                userName = "Ma_JunJun",
                email = "ma_junjun@qq.com"
            };

            //处理请求获取的页面。
            List<BaseNavigationItem> items =
            [
                new NavigationItem { navType = NavigationItemTypes.Content, displayName = "话术", tagName = "custom", iconPath = Symbol.Message,visibility = Visibility.Visible },
                new NavigationItem { navType = NavigationItemTypes.Content, displayName = "表情", tagName = "emoji", iconPath = Symbol.Emoji, visibility = Visibility.Visible },
                new NavigationItem { navType = NavigationItemTypes.Content, displayName = "文件", tagName = "file", iconPath = Symbol.OpenFile, visibility = Visibility.Visible },
                new NavigationItem { navType = NavigationItemTypes.Content, displayName = "视频", tagName = "video", iconPath = Symbol.Video, visibility = Visibility.Visible },
                new NavigationItem { navType = NavigationItemTypes.Content, displayName = "图片", tagName = "photo", iconPath = Symbol.BrowsePhotos, visibility = Visibility.Visible },
                new NavigationItem { navType = NavigationItemTypes.Content, displayName = "翻译", tagName = "translate", iconPath = Symbol.Scan, visibility = Visibility.Visible },
                //new NavigationItemEx<User> { navType = NavigationItemTypes.Custom | NavigationItemTypes.Footer, displayName = "MaJunJun", tagName = "user", iconPath = Symbol.People,customObject=user, visibility = Visibility.Visible },
            ];
            return items;
        }

    }
}
