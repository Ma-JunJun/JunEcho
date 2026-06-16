using CommonModel.Common.Enums;

using JunEcho.Model.Entities.Navigation.Impl;

using Microsoft.UI.Xaml;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JunEcho.Services
{
    internal class ScriptService
    {
        public List<NavigationItem> GetTitles()
        { 
            List<NavigationItem> items = [
                new NavigationItem{navType=NavigationItemTypes.Content,displayName="售前",iconPath=Symbol.Character,tagName="after"},
                new NavigationItem{navType=NavigationItemTypes.Content,displayName="售后",iconPath=Symbol.Character,tagName="before"},
                new NavigationItem{navType=NavigationItemTypes.Content,displayName="自定义",iconPath=Symbol.Character,tagName="custom"},
                new NavigationItem{navType=NavigationItemTypes.Content,displayName="公司通用",iconPath=Symbol.Character,tagName="public"}
                ];

            return items;
        }
    }
}
