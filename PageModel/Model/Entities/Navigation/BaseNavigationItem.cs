using CommonModel.Common.Enums;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PageModel.Model.Entities.Navigation
{
    internal interface BaseNavigationItem 
    {
        public NavigationItemTypes? navType { get; set; }
        public String? displayName { get; set; }
        public String? tagName { get; set; }
        public Symbol? iconPath { get; set; }

        public Visibility ? visibility { get; set; }

    }
}
