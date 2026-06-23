using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation;
using JunEcho.Model.Entities.Navigation.Impl;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JunEcho.Model.Selector
{
    public partial class NavigationDataTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? Content { get; set; }
        public DataTemplate? Footer { get; set; }
        public DataTemplate? Custom { get; set; }

        protected override DataTemplate SelectTemplateCore(object item)
        {
            if (item is BaseNavigationItem nv)
            {
                return nv.NavType switch
                {
                    NavigationItemTypes.Content => Content ?? base.SelectTemplateCore(item),
                    NavigationItemTypes.Footer  => Footer  ?? base.SelectTemplateCore(item),
                    _                            => Custom  ?? base.SelectTemplateCore(item),
                };
            }
            return base.SelectTemplateCore(item);
        }
    }
}
