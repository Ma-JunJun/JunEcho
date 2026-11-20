namespace CommonModel.Theming
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// 一套命名皮肤（Profile）。一份文档中可以保存多套皮肤，
    /// 通过 <see cref="ThemeProfileDocument.ActiveProfileId"/> 指定当前生效的皮肤。
    /// </summary>
    public sealed class ThemeProfile
    {
        /// <summary>唯一标识，例如 "dark"、"light"、"glass"、"wallpaper"、"custom-xxxx"。</summary>
        public string Id { get; set; } = "custom";

        /// <summary>显示名称。</summary>
        public string Name { get; set; } = "自定义";

        /// <summary>明暗倾向（供窗口标题栏使用）。</summary>
        public ThemeVariant Variant { get; set; } = ThemeVariant.Auto;

        /// <summary>全局层样式。</summary>
        public ThemeStyleOverride Global { get; set; } = new();

        /// <summary>窗口层样式。</summary>
        public ThemeWindowOverride Window { get; set; } = new();

        /// <summary>区域/页面层样式集合。</summary>
        public List<ThemeScopeEntry> Regions { get; set; } = new();

        /// <summary>控件层样式集合（支持控件类型键与实例键）。</summary>
        public List<ThemeScopeEntry> Controls { get; set; } = new();

        /// <summary>保留未知字段，避免旧版本程序回写时丢字段。</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extensions { get; set; }

        /// <summary>按 key 查找区域/页面条目。</summary>
        public ThemeScopeEntry? FindRegion(string? key)
            => string.IsNullOrWhiteSpace(key)
                ? null
                : Regions.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));

        /// <summary>按 key 查找控件条目（同时覆盖控件类型键与实例键）。</summary>
        public ThemeScopeEntry? FindControl(string? key)
            => string.IsNullOrWhiteSpace(key)
                ? null
                : Controls.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));

        /// <summary>获取或创建区域条目。</summary>
        public ThemeScopeEntry EnsureRegion(string key, string displayName)
        {
            var entry = FindRegion(key);
            if (entry is null)
            {
                entry = new ThemeScopeEntry { Key = key, DisplayName = displayName };
                Regions.Add(entry);
            }
            return entry;
        }

        /// <summary>获取或创建控件条目。</summary>
        public ThemeScopeEntry EnsureControl(string key, string displayName)
        {
            var entry = FindControl(key);
            if (entry is null)
            {
                entry = new ThemeScopeEntry { Key = key, DisplayName = displayName };
                Controls.Add(entry);
            }
            return entry;
        }

        public ThemeProfile Clone()
        {
            var clone = new ThemeProfile
            {
                Id = Id,
                Name = Name,
                Variant = Variant,
                Global = Global.Clone(),
                Window = Window.Clone(),
                Regions = Regions.Select(r => r.Clone()).ToList(),
                Controls = Controls.Select(c => c.Clone()).ToList(),
                Extensions = Extensions is null
                    ? null
                    : new Dictionary<string, JsonElement>(Extensions)
            };
            return clone;
        }
    }
}
