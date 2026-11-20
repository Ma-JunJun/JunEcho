namespace CommonModel.Theming
{
    /// <summary>
    /// 字体描述。所有属性为 null 表示“继承父层”。
    /// 字重范围 100-900（100 Thin / 400 Normal / 700 Bold / 900 Black）。
    /// </summary>
    public sealed class ThemeFontSpec
    {
        /// <summary>字体族名称，例如 "Segoe UI Variable Text"、"Microsoft YaHei UI"。</summary>
        public string? Family { get; set; }

        /// <summary>字号（DIP）。</summary>
        public double? Size { get; set; }

        /// <summary>字重（100-900）。</summary>
        public int? Weight { get; set; }

        /// <summary>是否斜体。</summary>
        public bool? Italic { get; set; }

        public ThemeFontSpec Clone() => new()
        {
            Family = Family,
            Size = Size,
            Weight = Weight,
            Italic = Italic
        };

        /// <summary>用 other 中非空的属性覆盖当前值。</summary>
        public void MergeFrom(ThemeFontSpec? other)
        {
            if (other is null)
            {
                return;
            }

            Family = other.Family ?? Family;
            Size = other.Size ?? Size;
            Weight = other.Weight ?? Weight;
            Italic = other.Italic ?? Italic;
        }
    }
}
