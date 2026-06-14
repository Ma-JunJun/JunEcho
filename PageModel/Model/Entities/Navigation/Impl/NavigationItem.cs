using CommonModel.Common.Enums;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using PageModel.Model.Entities.Navigation;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PageModel.Model.Entities.Navigation.Impl
{
    class NavigationItem : BaseNavigationItem
    {
        public NavigationItemTypes? navType { get  ; set  ; }
        public string? displayName { get  ; set  ; }
        public string? tagName { get  ; set  ; }
        public Symbol? iconPath { get  ; set  ; }
        public Visibility? visibility { get; set; }
    }
}
