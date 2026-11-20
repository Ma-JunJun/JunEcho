using System;

using Microsoft.UI.Xaml;

namespace JunEcho.Theming
{
    /// <summary>
    /// 元素参与主题的方式（按位组合）。不设置 Roles 时：
    /// 未挂 ControlKey 的元素不参与颜色应用；挂了 ControlKey 的元素默认应用背景/前景/边框。
    /// 字体则始终对 Control/TextBlock 生效（可用 IgnoreFont 关闭）。
    /// </summary>
    [Flags]
    public enum ThemeElementRoles
    {
        None = 0,
        Background = 1,
        Foreground = 2,
        Border = 4,
        Font = 8,
        All = Background | Foreground | Border | Font
    }

    /// <summary>
    /// 主题附加属性。控件外观仍由各样式文件决定，这里只声明“这个元素属于哪个作用域”。
    /// </summary>
    public static class ThemeProperties
    {
        /// <summary>区域/页面键，例如 page.settings。</summary>
        public static readonly DependencyProperty RegionKeyProperty = DependencyProperty.RegisterAttached(
            "RegionKey", typeof(string), typeof(ThemeProperties), new PropertyMetadata(null));

        /// <summary>控件实例/变体键，例如 control.button.primary。</summary>
        public static readonly DependencyProperty ControlKeyProperty = DependencyProperty.RegisterAttached(
            "ControlKey", typeof(string), typeof(ThemeProperties), new PropertyMetadata(null));

        /// <summary>本元素应用哪些角色。</summary>
        public static readonly DependencyProperty RolesProperty = DependencyProperty.RegisterAttached(
            "Roles", typeof(ThemeElementRoles), typeof(ThemeProperties), new PropertyMetadata(ThemeElementRoles.None));

        /// <summary>是否跳过字体应用（对整棵子树生效，向下继承；图标元素默认已跳过）。</summary>
        public static readonly DependencyProperty IgnoreFontProperty = DependencyProperty.RegisterAttached(
            "IgnoreFont", typeof(bool), typeof(ThemeProperties), new PropertyMetadata(false));

        public static string? GetRegionKey(DependencyObject element) => (string?)element.GetValue(RegionKeyProperty);

        public static void SetRegionKey(DependencyObject element, string? value) => element.SetValue(RegionKeyProperty, value);

        public static string? GetControlKey(DependencyObject element) => (string?)element.GetValue(ControlKeyProperty);

        public static void SetControlKey(DependencyObject element, string? value) => element.SetValue(ControlKeyProperty, value);

        public static ThemeElementRoles GetRoles(DependencyObject element) => (ThemeElementRoles)element.GetValue(RolesProperty);

        public static void SetRoles(DependencyObject element, ThemeElementRoles value) => element.SetValue(RolesProperty, value);

        public static bool GetIgnoreFont(DependencyObject element) => (bool)element.GetValue(IgnoreFontProperty);

        public static void SetIgnoreFont(DependencyObject element, bool value) => element.SetValue(IgnoreFontProperty, value);
    }
}
