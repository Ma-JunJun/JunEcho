namespace CommonModel.Theming
{
    /// <summary>
    /// 窗口背景（皮肤）格式。对应“多种皮肤格式”的能力集合。
    /// </summary>
    public enum ThemeSurfaceKind
    {
        /// <summary>纯色背景。</summary>
        SolidColor = 0,

        /// <summary>图片背景（自定义背景图）。</summary>
        Image = 1,

        /// <summary>线性渐变背景。</summary>
        Gradient = 2,

        /// <summary>亚克力（半透明模糊）背景。</summary>
        Acrylic = 3,

        /// <summary>完全透明窗口（仅保留内容）。</summary>
        Transparent = 4,

        /// <summary>云母（系统采样桌面）背景。</summary>
        Mica = 5
    }
}
