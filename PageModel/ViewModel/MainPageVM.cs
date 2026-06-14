using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;


using CommonModel.Common.Enums;
using PageModel.Model.Entities.Navigation.Impl;
using PageModel.Model.Entities.Navigation;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Collections.Generic;

using PageModel.Services;

namespace PageModel.ViewModel
{
    internal partial class MainPageVM : ObservableObject
    {
        private readonly MenuService menuService = new();

        [ObservableProperty]
        private ObservableCollection<BaseNavigationItem> navigationContentList = [];

      
        [ObservableProperty]
        ObservableCollection<BaseNavigationItem>  navigationFooterList = [];

        public MainPageVM()
        {
            List<BaseNavigationItem> data = menuService.GetUserNavigation();
            foreach (var item in data)
            {
                switch(item.navType)
                {
                    case NavigationItemTypes.Content:navigationContentList.Add(item); break;
                    case NavigationItemTypes.Footer | NavigationItemTypes.Custom:NavigationFooterList.Add(item); break;
                    case NavigationItemTypes.Footer:navigationFooterList.Add(item); break;
                }
            }
        }
        
    }
}
