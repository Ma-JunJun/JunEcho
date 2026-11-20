using System;
using System.IO;

namespace CommonModel.Common
{
    /// <summary>
    /// Centralized path configuration for the application.
    /// All file-system paths (DB, user data, resources) are resolved here.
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

        /// <summary>User file resources.</summary>
        public static string Files => Path.Combine(_root, "Files");

        /// <summary>Video resource files.</summary>
        public static string Videos => Path.Combine(_root, "Videos");

        /// <summary>Photo / image resource files.</summary>
        public static string Photos => Path.Combine(_root, "Photos");

        /// <summary>Theme root directory (delegates to <see cref="Theming.ThemePaths.Root"/>).</summary>
        public static string Themes => Theming.ThemePaths.Root;

        /// <summary>Theme configuration file (delegates to <see cref="Theming.ThemePaths.SettingsFile"/>).</summary>
        public static string ThemeSettings => Theming.ThemePaths.SettingsFile;

        /// <summary>User-provided theme background images (delegates to <see cref="Theming.ThemePaths.Backgrounds"/>).</summary>
        public static string ThemeBackgrounds => Theming.ThemePaths.Backgrounds;

        /// <summary>Skin import/export directory (delegates to <see cref="Theming.ThemePaths.Profiles"/>).</summary>
        public static string ThemeProfiles => Theming.ThemePaths.Profiles;

        /// <summary>
        /// Ensure the root directory and all subdirectories exist.
        /// Safe to call multiple times.
        /// </summary>
        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(_root);
            Directory.CreateDirectory(Emoji);
            Directory.CreateDirectory(Files);
            Directory.CreateDirectory(Videos);
            Directory.CreateDirectory(Photos);
            Theming.ThemePaths.EnsureDirectories();
        }
    }
}
