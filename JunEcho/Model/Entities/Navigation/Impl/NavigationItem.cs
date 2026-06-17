using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JunEcho.Model.Entities.Navigation.Impl
{
    class NavigationItem : BaseNavigationItem
    {
        public NavigationItemTypes? navType { get  ; set  ; }
        public string? displayName { get  ; set  ; }
        public string? tagName { get  ; set  ; }
        public Symbol? iconPath { get; set; } = Symbol.Add;
        public Visibility? visibility { get; set; }

        public static implicit operator NavigationItem?(SelectorItem? v)
        {
            throw new NotImplementedException();
        }
    }
}
