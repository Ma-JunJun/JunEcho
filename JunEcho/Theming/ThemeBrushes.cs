using System;

using CommonModel.Theming;

using Microsoft.UI.Xaml.Media;

using Windows.UI;

namespace JunEcho.Theming
{
    /// <summary>
    /// 主题契约（CommonModel.Theming）与 WinUI 类型之间的转换。
    /// </summary>
    public static class ThemeBrushes
    {
        /// <summary>把 #AARRGGBB 字符串转为颜色；无效返回 null。</summary>
        public static Color? ToColor(string? hex)
        {
            if (!ThemeColor.TryParse(hex, out var argb))
            {
                return null;
            }
            return Color.FromArgb(ThemeColor.GetA(argb), ThemeColor.GetR(argb), ThemeColor.GetG(argb), ThemeColor.GetB(argb));
        }

        /// <summary>把颜色格式化为 #AARRGGBB。</summary>
        public static string ToHex(Color color)
            => ThemeColor.ToHex((uint)(color.A << 24 | color.R << 16 | color.G << 8 | color.B));

        /// <summary>由 #AARRGGBB 创建纯色画刷；无效输入返回 null。</summary>
        public static SolidColorBrush? CreateBrush(string? hex)
        {
            var color = ToColor(hex);
            return color.HasValue ? new SolidColorBrush(color.Value) : null;
        }

        /// <summary>
        /// 按同一继承链取任意槽位的画刷；未定义返回 null，由调用方回退到继承/默认值。
        /// </summary>
        public static SolidColorBrush? Resolve(
            IThemeService theme,
            ThemeColorSlot slot,
            string? regionKey = null,
            string? controlKey = null,
            string? controlTypeKey = null)
        {
            if (theme is null)
            {
                return null;
            }

            var resolved = theme.Resolve(regionKey, controlKey, controlTypeKey).ResolveColor(slot);
            return resolved is null ? null : CreateBrush(resolved.Value.Value);
        }
    }
}
