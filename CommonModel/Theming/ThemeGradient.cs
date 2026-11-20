namespace CommonModel.Theming
{
    /// <summary>渐变色标。</summary>
    public sealed class ThemeGradientStop
    {
        /// <summary>颜色，#AARRGGBB。</summary>
        public string Color { get; set; } = "#FF000000";

        /// <summary>位置，0-1。</summary>
        public double Offset { get; set; }
    }

    /// <summary>窗口背景使用的线性渐变。</summary>
    public sealed class ThemeGradient
    {
        /// <summary>渐变角度（度），0 表示从左到右，90 表示从上到下。</summary>
        public double Angle { get; set; } = 90;

        public List<ThemeGradientStop> Stops { get; set; } = new();

        public ThemeGradient Clone() => new()
        {
            Angle = Angle,
            Stops = Stops.Select(s => new ThemeGradientStop { Color = s.Color, Offset = s.Offset }).ToList()
        };
    }
}
