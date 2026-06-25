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

        /// <summary>Emoji resource files.</summary>
        public static string Emoji => Path.Combine(_root, "Emoji");

        /// <summary>User file resources.</summary>
        public static string Files => Path.Combine(_root, "Files");

        /// <summary>Video resource files.</summary>
        public static string Videos => Path.Combine(_root, "Videos");

        /// <summary>Photo / image resource files.</summary>
        public static string Photos => Path.Combine(_root, "Photos");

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
        }
    }
}
