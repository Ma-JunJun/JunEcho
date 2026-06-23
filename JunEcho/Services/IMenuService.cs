using JunEcho.Model.Entities.Navigation;

using System.Collections.Generic;

namespace JunEcho.Services
{
    public interface IMenuService
    {
        IReadOnlyList<BaseNavigationItem> GetUserNavigation();
    }
}
