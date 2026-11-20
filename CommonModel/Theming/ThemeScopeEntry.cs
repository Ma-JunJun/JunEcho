namespace CommonModel.Theming
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// 一个可覆盖的作用域条目（区域/页面或控件）。
    /// Key 采用 ThemeKeys 中约定的字符串，例如 "page.settings"、"control.button"。
    /// </summary>
    public sealed class ThemeScopeEntry
    {
        /// <summary>作用域键，见 <see cref="ThemeKeys"/>。</summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>显示名称（设置页使用）。</summary>
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>该作用域的样式覆盖。</summary>
        public ThemeStyleOverride Style { get; set; } = new();

        /// <summary>保留未知字段，避免旧版本程序回写时丢字段。</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extensions { get; set; }

        public ThemeScopeEntry Clone() => new()
        {
            Key = Key,
            DisplayName = DisplayName,
            Style = Style.Clone(),
            Extensions = Extensions is null
                ? null
                : new Dictionary<string, JsonElement>(Extensions)
        };
    }
}
