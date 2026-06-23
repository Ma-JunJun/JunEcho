using CommonModel.Common.Enums;

namespace JunEcho.Model.Entities.Navigation
{
    /// <summary>
    /// Base class for navigation menu items.
    /// No UI types (Symbol/Visibility) — converted at the View boundary.
    /// </summary>
    public abstract class BaseNavigationItem
    {
        public NavigationItemTypes? NavType { get; set; }
        public string? DisplayName { get; set; }
        public string? TagName { get; set; }
        public NavigationIcon Icon { get; set; }
        public bool IsVisible { get; set; } = true;
    }
}
