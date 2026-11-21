using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using CommonModel.Theming;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JunEcho.Theming
{
    /// <summary>
    /// 把当前皮肤的 token 注入 Application.Resources，键名固定：
    /// Theme{Scope}{Slot}Brush / ThemeGlobalFontFamily / ThemeGlobalFontSize。
    /// 仅供模板/样式以 ThemeResource 引用；控件外观仍归各自样式文件，引擎不生成 Style。
    /// </summary>
    public static class ThemeResourceBridge
    {
        private const string BrushSuffix = "Brush";

        /// <summary>按当前生效皮肤刷新 token 资源。</summary>
        public static void Apply(IThemeService theme)
        {
            if (theme is null || Application.Current?.Resources is not ResourceDictionary resources)
            {
                return;
            }

            ApplyStyle(resources, "ThemeGlobal", theme.Resolve());
            ApplyStyle(resources, "ThemeWindow", theme.ResolveWindow().Style);
            ApplyFontFallback(resources, theme.Resolve());

            var profile = theme.ActiveProfile;
            // 控件键取“内置清单 ∪ 模块注册 ∪ 皮肤条目”，保证新增/旧配置缺失条目时键依然存在。
            var controlKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var descriptor in ThemeCatalog.DefaultControls)
            {
                controlKeys.TryAdd(descriptor.Key, descriptor.DisplayName);
            }
            foreach (var descriptor in ThemeCatalog.RegisteredControls)
            {
                controlKeys.TryAdd(descriptor.Key, descriptor.DisplayName);
            }
            foreach (var entry in profile.Controls)
            {
                controlKeys.TryAdd(entry.Key, entry.DisplayName);
            }

            foreach (var key in controlKeys.Keys)
            {
                ApplyStyle(resources, "ThemeControl" + ToPascal(key), theme.Resolve(null, key, key));
            }

            // 区域/页面键取“内置清单 ∪ 模块注册 ∪ 皮肤条目”，保证各模块页面/浮层键始终存在。
            var regionKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var descriptor in ThemeCatalog.DefaultRegions)
            {
                regionKeys.TryAdd(descriptor.Key, descriptor.DisplayName);
            }
            foreach (var descriptor in ThemeCatalog.RegisteredRegions)
            {
                regionKeys.TryAdd(descriptor.Key, descriptor.DisplayName);
            }
            foreach (var entry in profile.Regions)
            {
                regionKeys.TryAdd(entry.Key, entry.DisplayName);
            }

            foreach (var key in regionKeys.Keys)
            {
                ApplyStyle(resources, "ThemeRegion" + ToPascal(key), theme.Resolve(key));
            }
        }

        /// <summary>覆盖 WinUI 默认字体回退键，让延迟生成的容器也使用主题字体。</summary>
        private static void ApplyFontFallback(ResourceDictionary resources, ResolvedThemeStyle globalStyle)
        {
            var font = globalStyle.ToFontSpec();
            if (!string.IsNullOrWhiteSpace(font.Family))
            {
                var family = new Microsoft.UI.Xaml.Media.FontFamily(font.Family);
                resources["ContentControlThemeFontFamily"] = family;
            }
            if (font.Size.HasValue)
            {
                resources["ContentControlThemeFontSize"] = font.Size.Value;
            }
        }

        private static void ApplyStyle(ResourceDictionary resources, string prefix, ResolvedThemeStyle style)
        {
            foreach (var pair in style.Colors)
            {
                ApplyBrush(resources, prefix + pair.Key + BrushSuffix, pair.Value.Value);
            }

            var font = style.ToFontSpec();
            if (!string.IsNullOrWhiteSpace(font.Family))
            {
                resources[prefix + "FontFamily"] = new Microsoft.UI.Xaml.Media.FontFamily(font.Family);
            }
            if (font.Size.HasValue)
            {
                resources[prefix + "FontSize"] = font.Size.Value;
            }
            if (font.Weight.HasValue)
            {
                resources[prefix + "FontWeight"] = new Windows.UI.Text.FontWeight { Weight = (ushort)font.Weight.Value };
            }
            if (font.Italic.HasValue)
            {
                resources[prefix + "FontStyle"] = font.Italic.Value
                    ? Windows.UI.Text.FontStyle.Italic
                    : Windows.UI.Text.FontStyle.Normal;
            }
        }

        /// <summary>
        /// 原地更新已有画刷的 Color，而不是替换资源对象。
        /// ThemeResource 引用会缓存画刷实例，替换资源对象不会让已创建的控件立即变色；
        /// 修改同一实例的 Color 才能做到改完即见。
        /// </summary>
        private static void ApplyBrush(ResourceDictionary resources, string key, string hex)
        {
            var color = ThemeBrushes.ToColor(hex);
            if (color is null)
            {
                return;
            }

            if (resources.TryGetValue(key, out var existing) && existing is Microsoft.UI.Xaml.Media.SolidColorBrush brush)
            {
                brush.Color = color.Value;
                return;
            }

            resources[key] = new Microsoft.UI.Xaml.Media.SolidColorBrush(color.Value);
        }

        /// <summary>
        /// control.type.button → Button；control.button.primary → ButtonPrimary；
        /// region.navigation → Navigation；page.script → PageScript（保证页面键可区分）。
        /// </summary>
        private static string ToPascal(string key)
        {
            var builder = new StringBuilder();
            var parts = key.Split('.', StringSplitOptions.RemoveEmptyEntries);
            var isPage = parts.Length > 0 && string.Equals(parts[0], "page", StringComparison.OrdinalIgnoreCase);
            if (isPage)
            {
                builder.Append("Page");
            }

            foreach (var part in parts)
            {
                if (string.Equals(part, "type", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "control", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "region", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "page", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                builder.Append(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(part));
            }
            return builder.ToString();
        }
    }
}
