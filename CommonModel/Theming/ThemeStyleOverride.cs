namespace CommonModel.Theming
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// 一层样式覆盖。同一份结构被 Global / Window / Region / Control 复用；
    /// 任一属性为 null（或颜色字典中不存在该槽位）即表示继承上一层。
    /// </summary>
    public class ThemeStyleOverride
    {
        /// <summary>按槽位覆盖的颜色，值统一为 #AARRGGBB。</summary>
        public Dictionary<ThemeColorSlot, string> Colors { get; set; } = new();

        /// <summary>字体覆盖，null 表示整组继承。</summary>
        public ThemeFontSpec? Font { get; set; }

        /// <summary>圆角覆盖。</summary>
        public double? CornerRadius { get; set; }

        /// <summary>整体不透明度（0-1）。</summary>
        public double? Opacity { get; set; }

        /// <summary>边框粗细覆盖。</summary>
        public double? BorderThickness { get; set; }

        /// <summary>行高覆盖（仅控件条目生效）。</summary>
        public double? ItemHeight { get; set; }

        /// <summary>内容内边距覆盖（仅控件条目生效）。</summary>
        public double? ContentPadding { get; set; }

        /// <summary>保留未知字段，避免旧配置里新增字段在回写时丢失。</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extensions { get; set; }

        /// <summary>该层是否没有任何覆盖（用于加载旧皮肤时只补空条目）。</summary>
        [JsonIgnore]
        public bool IsEmpty
            => Colors.Count == 0
                && Font is null
                && CornerRadius is null
                && Opacity is null
                && BorderThickness is null
                && ItemHeight is null
                && ContentPadding is null
                && (Extensions is null || Extensions.Count == 0);

        public string? GetColor(ThemeColorSlot slot)
            => Colors.TryGetValue(slot, out var value) ? value : null;

        /// <summary>设置颜色；hex 为 null 时移除该槽位（回到继承）。</summary>
        public void SetColor(ThemeColorSlot slot, string? hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                Colors.Remove(slot);
            }
            else
            {
                Colors[slot] = hex;
            }
        }

        public void RemoveColor(ThemeColorSlot slot) => Colors.Remove(slot);

        public virtual ThemeStyleOverride Clone()
        {
            var clone = new ThemeStyleOverride
            {
                Colors = new Dictionary<ThemeColorSlot, string>(Colors),
                Font = Font?.Clone(),
                CornerRadius = CornerRadius,
                Opacity = Opacity,
                BorderThickness = BorderThickness,
                ItemHeight = ItemHeight,
                ContentPadding = ContentPadding,
                Extensions = Extensions is null
                    ? null
                    : new Dictionary<string, JsonElement>(Extensions)
            };
            return clone;
        }

        /// <summary>把本层复制到目标实例（供派生类 Clone 复用）。</summary>
        protected void CopyBaseTo(ThemeStyleOverride target)
        {
            target.Colors = new Dictionary<ThemeColorSlot, string>(Colors);
            target.Font = Font?.Clone();
            target.CornerRadius = CornerRadius;
            target.Opacity = Opacity;
            target.BorderThickness = BorderThickness;
            target.ItemHeight = ItemHeight;
            target.ContentPadding = ContentPadding;
            target.Extensions = Extensions is null
                ? null
                : new Dictionary<string, JsonElement>(Extensions);
        }
    }
}
