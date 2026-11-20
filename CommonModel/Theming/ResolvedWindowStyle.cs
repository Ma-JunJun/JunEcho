namespace CommonModel.Theming
{
    /// <summary>
    /// 窗口层解析结果：在通用样式之外，给出可直接驱动窗口背景的字段。
    /// </summary>
    public sealed class ResolvedWindowStyle
    {
        internal ResolvedWindowStyle(ThemeProfile profile, ResolvedThemeStyle style)
        {
            Style = style;
            Surface = profile.Window.Surface ?? ThemeSurfaceKind.Acrylic;
            ImagePath = profile.Window.BackgroundImagePath;
            ImageOpacity = Math.Clamp(profile.Window.BackgroundImageOpacity ?? 1d, 0d, 1d);
            Gradient = profile.Window.Gradient;
            Variant = profile.Variant;
        }

        /// <summary>窗口层的通用样式（颜色/字体/圆角/透明度）。</summary>
        public ResolvedThemeStyle Style { get; }

        /// <summary>背景格式。</summary>
        public ThemeSurfaceKind Surface { get; }

        /// <summary>背景图路径。</summary>
        public string? ImagePath { get; }

        /// <summary>背景图不透明度（0-1）。</summary>
        public double ImageOpacity { get; }

        /// <summary>渐变背景。</summary>
        public ThemeGradient? Gradient { get; }

        /// <summary>明暗倾向。</summary>
        public ThemeVariant Variant { get; }

        /// <summary>窗口背景色（Acrylic 时作为着色）。</summary>
        public string? BackgroundColor => Style.GetColor(ThemeColorSlot.Background);

        /// <summary>窗口整体不透明度（0-1），未设置时为 1。</summary>
        public double Opacity => Math.Clamp(Style.Opacity?.Value ?? 1d, 0d, 1d);

        /// <summary>窗口圆角。</summary>
        public double CornerRadius => Math.Max(0d, Style.CornerRadius?.Value ?? 0d);
    }
}
