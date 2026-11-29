namespace CommonModel.Theming
{
    using CommonModel.Common;

    /// <summary>背景图仓库的默认实现（主模块提供，配置层可替换）。</summary>
    public sealed class ThemeBackgroundLibrary : IThemeBackgroundLibrary
    {
        private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"
        };

        public string Import(string sourceFilePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
            if (!File.Exists(sourceFilePath))
            {
                throw new FileNotFoundException("背景图不存在", sourceFilePath)
                    .WithLocalization("SettingsPage_BackgroundNotFound");
            }

            var extension = Path.GetExtension(sourceFilePath);
            if (!SupportedExtensions.Contains(extension))
            {
                throw new NotSupportedException($"不支持的背景图格式：{extension}")
                    .WithLocalization("SettingsPage_BackgroundUnsupported", extension);
            }

            Directory.CreateDirectory(ThemePaths.Backgrounds);
            var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var destination = Path.Combine(ThemePaths.Backgrounds, fileName);
            File.Copy(sourceFilePath, destination, overwrite: false);
            return destination;
        }

        public IReadOnlyList<string> List()
        {
            if (!Directory.Exists(ThemePaths.Backgrounds))
            {
                return Array.Empty<string>();
            }

            return Directory
                .EnumerateFiles(ThemePaths.Backgrounds)
                .Where(path => SupportedExtensions.Contains(Path.GetExtension(path)))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public bool Delete(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            try
            {
                File.Delete(filePath);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
