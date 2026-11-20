namespace CommonModel.Theming
{
    /// <summary>
    /// 窗口层样式：在通用样式之外，额外描述窗口背景格式。
    /// 未设置（null）的属性继续继承 Global 层。
    /// </summary>
    public sealed class ThemeWindowOverride : ThemeStyleOverride
    {
        /// <summary>背景格式；null 表示继承默认（Acrylic）。</summary>
        public ThemeSurfaceKind? Surface { get; set; }

        /// <summary>自定义背景图路径（绝对路径）。</summary>
        public string? BackgroundImagePath { get; set; }

        /// <summary>背景图不透明度（0-1）。</summary>
        public double? BackgroundImageOpacity { get; set; }

        /// <summary>渐变背景；Surface 为 Gradient 时生效。</summary>
        public ThemeGradient? Gradient { get; set; }

        public override ThemeWindowOverride Clone()
        {
            var clone = new ThemeWindowOverride
            {
                Surface = Surface,
                BackgroundImagePath = BackgroundImagePath,
                BackgroundImageOpacity = BackgroundImageOpacity,
                Gradient = Gradient?.Clone()
            };
            CopyBaseTo(clone);
            return clone;
        }
    }
}
