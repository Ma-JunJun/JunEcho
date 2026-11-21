using System;

using CommonModel.Theming;

using Microsoft.UI;
using Microsoft.UI.Xaml.Media;

using Windows.UI;

namespace JunEcho.Theming
{
    /// <summary>
    /// 独立浮层（超级输入浮窗）的表面契约。
    /// 只从主题引擎取值：不读取窗口层（壁纸/渐变/材质），不持有主题文档，不缓存解析结果。
    /// </summary>
    public sealed record ThemeOverlaySurface(
        SolidColorBrush Background,
        SolidColorBrush Border,
        double CornerRadius,
        double Opacity,
        double ItemHeight,
        double ContentPadding);

    /// <summary>
    /// 浮层主题取值入口。调用方只接受返回值，主题变更后应再次调用。
    /// </summary>
    public static class ThemeOverlay
    {
        /// <summary>浮层使用的区域键。</summary>
        public const string RegionKey = ThemeKeys.RegionOverlay;

        /// <summary>候选行使用的控件实例键。</summary>
        public const string CandidateKey = "control.superinput.candidate";

        /// <summary>
        /// 一次性取浮层背景、边框、圆角、不透明度与候选行度量。
        /// 未覆盖时回落到引擎默认数据源（ThemeCatalog 常量）。
        /// </summary>
        public static ThemeOverlaySurface Resolve(IThemeService theme)
        {
            ArgumentNullException.ThrowIfNull(theme);

            var surface = theme.Resolve(RegionKey);
            var candidate = theme.Resolve(RegionKey, CandidateKey);

            return new ThemeOverlaySurface(
                ThemeBrushes.CreateBrush(surface.GetColor(ThemeColorSlot.Background))
                    ?? new SolidColorBrush(Colors.Transparent),
                ThemeBrushes.CreateBrush(surface.GetColor(ThemeColorSlot.Border))
                    ?? new SolidColorBrush(Colors.Transparent),
                surface.CornerRadius?.Value ?? 8,
                Math.Clamp(surface.Opacity?.Value ?? 1, 0, 1),
                candidate.ItemHeight?.Value ?? SuperInputThemeScopes.DefaultCandidateRowHeight,
                candidate.ContentPadding?.Value ?? SuperInputThemeScopes.DefaultCandidateContentPadding);
        }
    }
}
