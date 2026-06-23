using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Model.Entities;
using JunEcho.Model.Entities.Navigation;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System.Collections.Generic;
namespace JunEcho.Services.Impl
{
    internal class MenuService
    {
        public List<BaseNavigationItem> GetUserNavigation()
        {
            User user = new()
            {
                UserAvatar = new System.Uri("ms-appx:///Assets/icon/appicon.jpg"),
                UserName = "Ma_JunJun",
                Email = "ma_junjun@qq.com"
            };

            return
            [
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "话术",    TagName = "custom",    IconPath = Symbol.Message,      Visibility = Visibility.Visible },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "表情",    TagName = "emoji",     IconPath = Symbol.Emoji,        Visibility = Visibility.Visible },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "文件",    TagName = "file",      IconPath = Symbol.OpenFile,     Visibility = Visibility.Visible },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "视频",    TagName = "video",     IconPath = Symbol.Video,        Visibility = Visibility.Visible },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "图片",    TagName = "photo",     IconPath = Symbol.BrowsePhotos, Visibility = Visibility.Visible },
                new NavigationItem { NavType = NavigationItemTypes.Content, DisplayName = "翻译",    TagName = "translate", IconPath = Symbol.Scan,         Visibility = Visibility.Visible },
            ];
        }

    }
}

