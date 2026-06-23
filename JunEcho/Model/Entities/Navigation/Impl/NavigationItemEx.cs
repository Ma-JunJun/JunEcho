using CommonModel.Common.Enums;
using JunEcho.Model.Entities.Navigation;

using Microsoft.UI.Xaml;

namespace JunEcho.Model.Entities.Navigation.Impl
{
    public class NavigationItemEx<T> : BaseNavigationItem
    {
        public T? CustomObject { get; set; }
    }
}
