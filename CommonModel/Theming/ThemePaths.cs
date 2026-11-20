namespace CommonModel.Theming
{
    /// <summary>
    /// 主题相关文件路径（集中管理，避免散落）。
    /// 目录集中在 %LocalAppData%/JunEcho 下，与 AppDataPaths 保持一致。
    /// </summary>
    public static class ThemePaths
    {
        /// <summary>皮肤配置目录。</summary>
        public static string Root => Path.Combine(Common.AppDataPaths.Root, "Themes");

        /// <summary>皮肤配置文件（单个 JSON，包含全部命名皮肤）。</summary>
        public static string SettingsFile => Path.Combine(Common.AppDataPaths.Root, "theme.json");

        /// <summary>自定义背景图目录。</summary>
        public static string Backgrounds => Path.Combine(Common.AppDataPaths.Root, "ThemeBackgrounds");

        /// <summary>皮肤导入/导出目录。</summary>
        public static string Profiles => Path.Combine(Common.AppDataPaths.Root, "ThemeProfiles");

        /// <summary>确保主题相关目录存在。</summary>
        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Backgrounds);
            Directory.CreateDirectory(Profiles);
        }
    }
}
