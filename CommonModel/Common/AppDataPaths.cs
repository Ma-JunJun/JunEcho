using System;
using System.IO;

namespace CommonModel.Common
{
    /// <summary>
    /// Centralized path configuration for the application.
    /// All file-system paths (DB, user data, resources) are resolved here.
    /// <para>本类是用户数据路径的唯一 owner：其他层只允许调用，不得自行拼接
    /// LocalApplicationData / JunEcho 等基准目录。</para>
    /// </summary>
    public static class AppDataPaths
    {
        private static readonly string _root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "JunEcho");

        /// <summary>Root data directory: %LocalAppData%/JunEcho</summary>
        public static string Root => _root;

        /// <summary>SQLite database file path.</summary>
        public static string Database => Path.Combine(_root, "JunEcho.db");

        /// <summary>General application settings file (unrelated to themes).</summary>
        public static string AppSettings => Path.Combine(_root, "app-settings.json");

        /// <summary>Emoji resource files.</summary>
        public static string Emoji => Path.Combine(_root, "Emoji");

        /// <summary>
        /// Emoji 缓存目录：%LocalAppData%/JunEcho/Emoji/Cache。
        /// <para>消费方不得再写 "Cache" 字面量，统一调用本属性。</para>
        /// </summary>
        public static string EmojiCache => Path.Combine(Emoji, "Cache");

        /// <summary>User file resources.</summary>
        public static string Files => Path.Combine(_root, "Files");

        /// <summary>Video resource files.</summary>
        public static string Videos => Path.Combine(_root, "Videos");

        /// <summary>Photo / image resource files.</summary>
        public static string Photos => Path.Combine(_root, "Photos");

        /// <summary>Theme root directory. 兼容别名：新代码请直接使用 <see cref="Theming.ThemePaths.Root"/>。</summary>
        public static string Themes => Theming.ThemePaths.Root;

        /// <summary>Theme configuration file. 兼容别名：新代码请直接使用 <see cref="Theming.ThemePaths.SettingsFile"/>。</summary>
        public static string ThemeSettings => Theming.ThemePaths.SettingsFile;

        /// <summary>Theme background images. 兼容别名：新代码请直接使用 <see cref="Theming.ThemePaths.Backgrounds"/>。</summary>
        public static string ThemeBackgrounds => Theming.ThemePaths.Backgrounds;

        /// <summary>Skin import/export directory. 兼容别名：新代码请直接使用 <see cref="Theming.ThemePaths.Profiles"/>。</summary>
        public static string ThemeProfiles => Theming.ThemePaths.Profiles;

        /// <summary>
        /// 诊断日志目录：%LocalAppData%/JunEcho/Diagnostics。
        /// </summary>
        public static string Diagnostics => Path.Combine(_root, "Diagnostics");

        /// <summary>
        /// 超级输入浮窗专用诊断日志：…/Diagnostics/superinput.log。
        /// <para>唯一写入方为超级输入浮窗；UTF-8、只追加、单进程单实例，不跨模块加锁。
        /// 行格式统一为 <c>--- HH:mm:ss.fff &lt;正文&gt;</c>，每行一条事件。</para>
        /// </summary>
        public static string SuperInputLog => Path.Combine(Diagnostics, "superinput.log");

        /// <summary>
        /// 通知窗口专用诊断日志：…/Diagnostics/notification.log。
        /// <para>唯一写入方为通知窗口；UTF-8、只追加、单进程单实例，不跨模块加锁。
        /// 行格式统一为 <c>--- HH:mm:ss.fff &lt;正文&gt;</c>，每行一条事件。</para>
        /// </summary>
        public static string NotificationLog => Path.Combine(Diagnostics, "notification.log");

        /// <summary>
        /// 兼容入口：历史共用的 superinput-diag.log。新代码禁用，
        /// 请改用 <see cref="SuperInputLog"/> 或 <see cref="NotificationLog"/>。
        /// </summary>
        [Obsolete("请改用 AppDataPaths.SuperInputLog 或 AppDataPaths.NotificationLog。")]
        public static string DiagnosticsLog => Path.Combine(_root, "superinput-diag.log");

        /// <summary>
        /// Ensure the root directory and all subdirectories exist.
        /// Safe to call multiple times.
        /// </summary>
        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(_root);
            Directory.CreateDirectory(Emoji);
            Directory.CreateDirectory(EmojiCache);
            Directory.CreateDirectory(Files);
            Directory.CreateDirectory(Videos);
            Directory.CreateDirectory(Photos);
            Directory.CreateDirectory(Diagnostics);
            Theming.ThemePaths.EnsureDirectories();
        }
    }
}
