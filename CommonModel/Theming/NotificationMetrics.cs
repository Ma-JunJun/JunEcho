namespace CommonModel.Theming
{
    /// <summary>
    /// 通知浮窗的唯一尺寸来源：宽度、外边距、条间距、每条基准高度、内边距与行内字号。
    /// 主题默认数据与窗口摆放都从这里取值，后续微调只改这一处。
    /// </summary>
    public static class NotificationMetrics
    {
        /// <summary>单条提示的固定宽度（DIP）；在锚定工作区内水平居中，越界时夹进工作区。</summary>
        public const double Width = 550;

        /// <summary>提示组距工作区边缘的外边距（DIP），越界夹取时用于保留必要间隙。</summary>
        public const double Margin = 24;

        /// <summary>多条提示之间的间距，同时用于排除区避让（DIP）。</summary>
        public const double Spacing = 2;

        /// <summary>单条提示的基准高度（DIP）；正文撑高时以实际高度为准。</summary>
        public const double ItemHeight = 11;

        /// <summary>单条提示的内边距（DIP）。</summary>
        public const double ContentPadding = 3;

        /// <summary>标题与正文的字号（DIP）；高度下限由它决定，不靠裁切文字凑高度。</summary>
        public const double FontSize = 9;

        /// <summary>级别图标与关闭按钮图标的字号（DIP）。</summary>
        public const double GlyphFontSize = 9;

        /// <summary>关闭按钮图标的字号（DIP）。</summary>
        public const double CloseGlyphFontSize = 6;

        /// <summary>关闭按钮的边长（DIP）。</summary>
        public const double CloseButtonSize = 12;

        /// <summary>左侧级别色条宽度（DIP）。</summary>
        public const double AccentBarWidth = 2;

        /// <summary>行内各列间距（DIP）。</summary>
        public const double ContentColumnSpacing = 5;

        /// <summary>标题与正文之间的间距（DIP）。</summary>
        public const double InnerSpacing = 1;
    }
}
