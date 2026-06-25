using CommonModel.Common.Enums;

namespace CommonModel.Entities.Navigation.Impl
{
    public class NavigationItemEx<T> : BaseNavigationItem
    {
        public T? CustomObject { get; set; }
    }
}


