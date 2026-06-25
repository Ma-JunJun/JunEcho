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

        /// <summary>User resources directory (emojis, images, etc.).</summary>
        public static string Resources => Path.Combine(_root, "Resources");

        /// <summary>
        /// Ensure the root directory and subdirectories exist.
        /// Safe to call multiple times.
        /// </summary>
        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(_root);
            Directory.CreateDirectory(Resources);
        }
    }
}
