using CommonModel.Common.Enums;

namespace CommonModel.Theming
{
    /// <summary>
    /// 主题作用域键规范。所有 Key 均为大小写不敏感字符串。
    /// <para>
    /// 固定键：见 <see cref="Global"/>、<see cref="Window"/>。
    /// 区域/页面：<c>region.navigation</c>、<c>region.content</c>、<c>region.titlebar</c>、
    /// <c>page.settings</c>、<c>page.emoji</c>、<c>page.script</c>（旧键 <c>page.custom</c> 为兼容别名），以及更细的 <c>page.&lt;页面&gt;.&lt;区域&gt;</c>。
    /// 控件类型：<c>control.type.&lt;控件类型名小写&gt;</c>（如 control.type.button）。
    /// 控件实例/变体：任意实例键（如 control.button.primary），通过附加属性 ControlKey 挂到元素上。
    /// </para>
    /// <para>注意：Key 只表示“作用域”，颜色槽位不拼进 Key，而是放在 Style.Colors 字典里。</para>
    /// </summary>
    public static class ThemeKeys
    {
        /// <summary>全局层固定键。</summary>
        public const string Global = "global";

        /// <summary>窗口层固定键。</summary>
        public const string Window = "window";

        /// <summary>导航栏区域。</summary>
        public const string RegionNavigation = "region.navigation";

        /// <summary>内容区区域。</summary>
        public const string RegionContent = "region.content";

        /// <summary>标题栏区域。</summary>
        public const string RegionTitleBar = "region.titlebar";

        /// <summary>独立浮层区域（超级输入浮窗）。不继承窗口层材质与背景。</summary>
        public const string RegionOverlay = "region.overlay";

        /// <summary>通知提示区域（独立通知窗口）。不继承窗口层材质与背景。</summary>
        public const string RegionNotification = "region.notification";

        /// <summary>是否为独立浮层区域键。</summary>
        public static bool IsOverlay(string? key)
            => string.Equals(key, RegionOverlay, StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, RegionNotification, StringComparison.OrdinalIgnoreCase);

        /// <summary>由页面身份生成页面键，例如 <c>page.script</c>。</summary>
        public static string Page(PageTag tag) => "page." + PageIds.Get(tag);

        /// <summary>由页面名生成页面键。</summary>
        public static string Page(string pageName) => "page." + Normalize(pageName);

        /// <summary>页面内的子区域键，例如 page.settings.preview。</summary>
        public static string PageArea(string pageName, string area)
            => Page(pageName) + "." + Normalize(area);

        /// <summary>控件类型键，例如 control.type.button。</summary>
        public static string ControlType(string typeName) => "control.type." + Normalize(typeName);

        /// <summary>控件实例/变体键，例如 control.button.primary。</summary>
        public static string ControlInstance(string instanceName) => "control." + Normalize(instanceName);

        private static string Normalize(string? value)
            => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }
}
