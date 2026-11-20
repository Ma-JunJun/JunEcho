namespace CommonModel.Theming
{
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

        public ThemeScopeEntry Clone() => new()
        {
            Key = Key,
            DisplayName = DisplayName,
            Style = Style.Clone()
        };
    }
}
