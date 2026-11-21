using System.Runtime.CompilerServices;

using CommonModel.Common.Enums;
using CommonModel.Theming;

namespace JunEcho.Theming
{
    /// <summary>设置页主题作用域注册。</summary>
    internal static class SettingsThemeScopes
    {
        [ModuleInitializer]
        internal static void Register()
        {
            ThemeCatalog.RegisterScopes(
                regions:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.Page(PageTag.SETTINGS), "设置页")
                ]);
        }
    }
}
