using CommonModel.Common.Enums;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JunEcho.Model.Entities.Navigation
{
    /// <summary>
    /// Base class for navigation menu items used in the NavigationView.
    /// </summary>
    public abstract class BaseNavigationItem
    {
        public NavigationItemTypes? NavType { get; set; }
        public string? DisplayName { get; set; }
        public string? TagName { get; set; }
        public Symbol? IconPath { get; set; }
        public Visibility? Visibility { get; set; }
    }
}
