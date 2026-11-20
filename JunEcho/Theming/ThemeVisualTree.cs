using System;

using CommonModel.Theming;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;

namespace JunEcho.Theming
{
    /// <summary>
    /// 把主题令牌应用到视觉树。松耦合：只有显式挂了
    /// <see cref="ThemeProperties.ControlKey"/> / <see cref="ThemeProperties.RegionKey"/> 的元素才应用颜色；
    /// 字体对 Control/TextBlock 全量生效（可用 IgnoreFont 关闭）。
    /// 样式文件结构不受影响，控件外观仍归各自样式文件。
    /// </summary>
    public static class ThemeVisualTree
    {
        /// <summary>对以 root 为根的子树应用主题。</summary>
        public static void Apply(FrameworkElement root, IThemeService theme, string? regionKey = null)
        {
            if (root is null)
            {
                return;
            }
            ApplyElement(root, theme, regionKey, suppressFont: false);
        }

        /// <summary>
        /// 对单个元素（含其子树）应用主题。
        /// 供延迟生成的容器（NavigationViewItem/TreeViewItem 等）在 Loaded 或
        /// ContainerContentChanging 时补调，保证字体与颜色立即生效。
        /// </summary>
        public static void ApplyTo(FrameworkElement element, IThemeService theme, string? regionKey = null)
            => Apply(element, theme, regionKey);

        /// <summary>
        /// 应用当前 XamlRoot 下所有打开的弹层（ContentDialog/Flyout/Menu 等）。
        /// 无弹窗时静默返回。
        /// </summary>
        public static void ApplyOpenPopups(XamlRoot? xamlRoot, IThemeService theme, string? regionKey = null)
        {
            if (xamlRoot is null || theme is null)
            {
                return;
            }

            foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(xamlRoot))
            {
                if (popup.Child is FrameworkElement child)
                {
                    Apply(child, theme, regionKey);
                }
            }
        }

        private static void ApplyElement(FrameworkElement element, IThemeService theme, string? inheritedRegion, bool suppressFont)
        {
            var region = ThemeProperties.GetRegionKey(element) ?? inheritedRegion;
            var controlKey = ThemeProperties.GetControlKey(element);

            // 图标元素（SymbolIcon/FontIcon/AnimatedIcon/ImageIcon）内部用图标字体渲染 glyph，
            // 必须对整棵子树跳过字体下发，否则会被主题字体覆盖导致图标丢失。
            // IgnoreFont 同样向下继承。
            var suppressFontForSubtree = suppressFont
                || element is IconElement
                || ThemeProperties.GetIgnoreFont(element);

            var roles = ThemeProperties.GetRoles(element);
            if (roles == ThemeElementRoles.None && !string.IsNullOrWhiteSpace(controlKey))
            {
                roles = ThemeElementRoles.Background | ThemeElementRoles.Foreground | ThemeElementRoles.Border;
            }

            var controlTypeKey = ThemeKeys.ControlType(element.GetType().Name);
            var style = theme.Resolve(region, controlKey, controlTypeKey);

            if (!suppressFontForSubtree)
            {
                ApplyFont(element, style);
            }
            if (roles != ThemeElementRoles.None)
            {
                ApplyColors(element, style, roles);
            }

            var count = VisualTreeHelper.GetChildrenCount(element);
            for (var i = 0; i < count; i++)
            {
                if (VisualTreeHelper.GetChild(element, i) is FrameworkElement child)
                {
                    ApplyElement(child, theme, region, suppressFontForSubtree);
                }
            }
        }

        private static void ApplyFont(FrameworkElement element, ResolvedThemeStyle style)
        {
            var family = style.FontFamily?.Value;
            var size = style.FontSize?.Value;
            var weight = style.FontWeight?.Value;
            var italic = style.FontItalic?.Value;

            if (element is Control control)
            {
                if (!string.IsNullOrWhiteSpace(family))
                {
                    control.FontFamily = new FontFamily(family);
                }
                if (size.HasValue)
                {
                    control.FontSize = size.Value;
                }
                if (weight.HasValue)
                {
                    control.FontWeight = new FontWeight { Weight = (ushort)weight.Value };
                }
                if (italic.HasValue)
                {
                    control.FontStyle = italic.Value ? FontStyle.Italic : FontStyle.Normal;
                }
            }
            else if (element is TextBlock textBlock)
            {
                // 模板内的图标文本（InfoBar 等）不是 IconElement，需单独识别：
                // 先看字体族是否已是图标字体，再看是否为单个私用区字符。
                if (IsGlyphTextBlock(textBlock))
                {
                    return;
                }

                if (!string.IsNullOrWhiteSpace(family))
                {
                    textBlock.FontFamily = new FontFamily(family);
                }
                if (size.HasValue)
                {
                    textBlock.FontSize = size.Value;
                }
                if (weight.HasValue)
                {
                    textBlock.FontWeight = new FontWeight { Weight = (ushort)weight.Value };
                }
                if (italic.HasValue)
                {
                    textBlock.FontStyle = italic.Value ? FontStyle.Italic : FontStyle.Normal;
                }
            }
        }

        /// <summary>
        /// 判断 TextBlock 是否是图标字形文本。判定顺序：
        /// 1) 字体族已包含 Segoe Fluent Icons / Segoe MDL2 Assets（最具体，优先）；
        /// 2) Text 恰为单个私用区字符 U+E000–U+F8FF。
        /// 多字符文本即使含私用区字符也不跳过，避免误伤正文。
        /// </summary>
        private static bool IsGlyphTextBlock(TextBlock textBlock)
        {
            var family = textBlock.FontFamily?.Source;
            if (!string.IsNullOrEmpty(family) &&
                (family.Contains("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase) ||
                 family.Contains("Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            var text = textBlock.Text;
            return text.Length == 1 && text[0] >= '\uE000' && text[0] <= '\uF8FF';
        }

        private static void ApplyColors(FrameworkElement element, ResolvedThemeStyle style, ThemeElementRoles roles)
        {
            var background = roles.HasFlag(ThemeElementRoles.Background)
                ? ThemeBrushes.CreateBrush(style.GetColor(ThemeColorSlot.Background))
                : null;
            var foreground = roles.HasFlag(ThemeElementRoles.Foreground)
                ? ThemeBrushes.CreateBrush(style.GetColor(ThemeColorSlot.Foreground))
                : null;
            var border = roles.HasFlag(ThemeElementRoles.Border)
                ? ThemeBrushes.CreateBrush(style.GetColor(ThemeColorSlot.Border))
                : null;
            var thickness = style.BorderThickness?.Value;
            var corner = style.CornerRadius?.Value;

            switch (element)
            {
                case Border borderElement:
                    if (background is not null)
                    {
                        borderElement.Background = background;
                    }
                    if (border is not null)
                    {
                        borderElement.BorderBrush = border;
                    }
                    if (thickness.HasValue)
                    {
                        borderElement.BorderThickness = new Thickness(thickness.Value);
                    }
                    if (corner.HasValue)
                    {
                        borderElement.CornerRadius = new CornerRadius(corner.Value);
                    }
                    break;

                case Panel panel:
                    if (background is not null)
                    {
                        panel.Background = background;
                    }
                    break;

                case Control control:
                    if (background is not null)
                    {
                        control.Background = background;
                    }
                    if (foreground is not null)
                    {
                        control.Foreground = foreground;
                    }
                    if (border is not null)
                    {
                        control.BorderBrush = border;
                    }
                    if (thickness.HasValue)
                    {
                        control.BorderThickness = new Thickness(thickness.Value);
                    }
                    if (corner.HasValue)
                    {
                        control.CornerRadius = new CornerRadius(corner.Value);
                    }
                    if (control is TextBox textBox &&
                        ThemeBrushes.CreateBrush(style.GetColor(ThemeColorSlot.PlaceholderForeground)) is { } placeholder)
                    {
                        textBox.PlaceholderForeground = placeholder;
                    }
                    break;

                case TextBlock textBlock:
                    if (foreground is not null)
                    {
                        textBlock.Foreground = foreground;
                    }
                    break;
            }

            if (style.Opacity.HasValue)
            {
                element.Opacity = Math.Clamp(style.Opacity.Value.Value, 0d, 1d);
            }
        }
    }
}
