namespace CommonModel.Theming
{
    /// <summary>
    /// 某一作用域（区域/控件）完整解析后的样式。
    /// 颜色按槽位给出“有效值 + 来源层级”；字体/圆角/透明度同样记录来源层级。
    /// </summary>
    public sealed class ResolvedThemeStyle
    {
        private readonly Dictionary<ThemeColorSlot, ResolvedValue<string>> _colors = new();

        internal ResolvedThemeStyle(IReadOnlyList<(ThemeLayer Layer, ThemeStyleOverride Style)> layers)
        {
            foreach (var (layer, style) in layers)
            {
                HighestLayer = layer;

                foreach (var pair in style.Colors)
                {
                    if (!string.IsNullOrWhiteSpace(pair.Value))
                    {
                        _colors[pair.Key] = new ResolvedValue<string>(pair.Value, layer);
                    }
                }

                var font = style.Font;
                if (font is not null)
                {
                    if (!string.IsNullOrWhiteSpace(font.Family))
                    {
                        FontFamily = new ResolvedValue<string>(font.Family, layer);
                    }
                    if (font.Size.HasValue)
                    {
                        FontSize = new ResolvedValue<double>(font.Size.Value, layer);
                    }
                    if (font.Weight.HasValue)
                    {
                        FontWeight = new ResolvedValue<int>(font.Weight.Value, layer);
                    }
                    if (font.Italic.HasValue)
                    {
                        FontItalic = new ResolvedValue<bool>(font.Italic.Value, layer);
                    }
                }

                if (style.CornerRadius.HasValue)
                {
                    CornerRadius = new ResolvedValue<double>(style.CornerRadius.Value, layer);
                }
                if (style.Opacity.HasValue)
                {
                    Opacity = new ResolvedValue<double>(style.Opacity.Value, layer);
                }
                if (style.BorderThickness.HasValue)
                {
                    BorderThickness = new ResolvedValue<double>(style.BorderThickness.Value, layer);
                }

                // 度量只对控件条目生效，区域/页面条目忽略。
                if (layer == ThemeLayer.Control)
                {
                    if (style.ItemHeight.HasValue)
                    {
                        ItemHeight = new ResolvedValue<double>(style.ItemHeight.Value, layer);
                    }
                    if (style.ContentPadding.HasValue)
                    {
                        ContentPadding = new ResolvedValue<double>(style.ContentPadding.Value, layer);
                    }
                }
            }
        }

        /// <summary>实际生效的最高层级（没有任何覆盖时为 null）。</summary>
        public ThemeLayer? HighestLayer { get; }

        /// <summary>所有已解析颜色槽位。</summary>
        public IReadOnlyDictionary<ThemeColorSlot, ResolvedValue<string>> Colors => _colors;

        public ResolvedValue<string>? FontFamily { get; }

        public ResolvedValue<double>? FontSize { get; }

        public ResolvedValue<int>? FontWeight { get; }

        public ResolvedValue<bool>? FontItalic { get; }

        public ResolvedValue<double>? CornerRadius { get; }

        public ResolvedValue<double>? Opacity { get; }

        public ResolvedValue<double>? BorderThickness { get; }

        /// <summary>行高（仅控件条目可覆盖）。</summary>
        public ResolvedValue<double>? ItemHeight { get; }

        /// <summary>内容内边距（仅控件条目可覆盖）。</summary>
        public ResolvedValue<double>? ContentPadding { get; }

        /// <summary>按槽位取解析结果。</summary>
        public ResolvedValue<string>? ResolveColor(ThemeColorSlot slot)
            => _colors.TryGetValue(slot, out var value) ? value : null;

        /// <summary>按槽位取有效颜色字符串。</summary>
        public string? GetColor(ThemeColorSlot slot) => ResolveColor(slot)?.Value;

        /// <summary>一次性取整组颜色（有效值），便于 UI 层批量应用。</summary>
        public Dictionary<ThemeColorSlot, string> GetColorValues()
            => _colors.ToDictionary(p => p.Key, p => p.Value.Value);

        /// <summary>合并为一份字体描述（只包含有值的属性）。</summary>
        public ThemeFontSpec ToFontSpec()
        {
            var spec = new ThemeFontSpec
            {
                Family = FontFamily?.Value,
                Size = FontSize?.Value,
                Weight = FontWeight?.Value,
                Italic = FontItalic?.Value
            };
            return spec;
        }
    }
}
