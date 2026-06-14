using JunEcho.Model.Entities.Navigation.Impl;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using JunEcho.Common.Enums;
using PageModel.Model.Entities.Navigation;

namespace PageModel.Model.Selector
{
    partial class NavigationDataTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? Content { get; set; }
        public DataTemplate ? Footer { get; set; }
        public DataTemplate ? Custom { get; set; }
        protected override DataTemplate SelectTemplateCore(object item)
        {
            if (item != null)
            {
                if (item is BaseNavigationItem nv)
                {
                    switch (nv.navType)
                    {
                        case NavigationItemTypes.Content: return Content ?? base.SelectTemplateCore(item);
                        case NavigationItemTypes.Footer: return Footer ?? base.SelectTemplateCore(item);
                        case NavigationItemTypes.Header:
                        case Enums.NavigationItemTypes.Custom:
                        default: return Custom ?? base.SelectTemplateCore(item);
                    }
                }
            }
            return base.SelectTemplateCore(item);
        }
    }
}
