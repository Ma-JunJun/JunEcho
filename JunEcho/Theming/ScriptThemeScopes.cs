using System.Runtime.CompilerServices;

using CommonModel.Common.Enums;
using CommonModel.Theming;

namespace JunEcho.Theming
{
    /// <summary>
    /// 脚本页主题作用域注册。程序集加载时登记，保证 EnsureScopes 合并进皮肤
    /// 且 ThemeResourceBridge 产出页级/实例级 token 键。
    /// </summary>
    internal static class ScriptThemeScopes
    {
        [ModuleInitializer]
        internal static void Register()
        {
            ThemeCatalog.RegisterScopes(
                regions:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.Page("script"), "脚本页"),
                    // 历史别名：脚本页的导航 tag 为 custom，保留该键便于旧配置继续生效。
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.Page(PageTag.CUSTOM), "脚本页（兼容键）")
                ],
                controls:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.navigation"), "脚本页-顶部导航"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.tree"), "脚本页-话术树"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.tree.text"), "脚本页-树节点文本"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.dialog"), "脚本页-编辑弹窗"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.confirmdialog"), "脚本页-删除确认弹窗"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.dialog.textbox"), "脚本页-编辑输入框"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.progress"), "脚本页-加载环"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.menu.item"), "脚本页-右键菜单项")
                ]);
        }
    }
}
