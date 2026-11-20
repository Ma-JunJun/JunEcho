namespace CommonModel.Theming
{
    /// <summary>
    /// 颜色槽位。每一个控件都可以按这些槽位逐个覆盖颜色。
    /// 具体控件可以只使用其中一部分槽位，未使用的槽位会被忽略。
    /// </summary>
    public enum ThemeColorSlot
    {
        /// <summary>背景色。</summary>
        Background = 0,

        /// <summary>前景（文字）色。</summary>
        Foreground = 1,

        /// <summary>边框色。</summary>
        Border = 2,

        /// <summary>强调色（选中、滑块、开关等）。</summary>
        Accent = 3,

        /// <summary>悬停背景色。</summary>
        HoverBackground = 4,

        /// <summary>按下背景色。</summary>
        PressedBackground = 5,

        /// <summary>选中态背景色。</summary>
        SelectedBackground = 6,

        /// <summary>选中态前景色。</summary>
        SelectedForeground = 7,

        /// <summary>禁用态前景色。</summary>
        DisabledForeground = 8,

        /// <summary>占位文本色。</summary>
        PlaceholderForeground = 9,

        /// <summary>图标色。</summary>
        Icon = 10
    }
}
