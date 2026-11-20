using System.Text.Json;

namespace CommonModel.Theming
{
    /// <summary>
    /// 默认的 JSON 单文件持久化实现（主模块提供，保证设置页开箱可用）。
    /// 配置层如需更复杂的迁移/备份，可实现同一接口并在 DI 中替换。
    /// </summary>
    public sealed class JsonThemeSettingsStore : IThemeSettingsStore
    {
        private readonly string _filePath;

        public JsonThemeSettingsStore(string? filePath = null)
        {
            _filePath = string.IsNullOrWhiteSpace(filePath) ? ThemePaths.SettingsFile : filePath;
        }

        /// <summary>实际使用的配置文件路径。</summary>
        public string FilePath => _filePath;

        public ThemeProfileDocument Load()
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    return ThemeCatalog.CreateDefaultDocument();
                }

                var json = File.ReadAllText(_filePath);
                var document = ThemeJson.Deserialize<ThemeProfileDocument>(json);
                if (document is null || document.Profiles.Count == 0)
                {
                    return ThemeCatalog.CreateDefaultDocument();
                }

                return document;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return ThemeCatalog.CreateDefaultDocument();
            }
        }

        public void Save(ThemeProfileDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);

            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var json = ThemeJson.Serialize(document);

            var tempPath = _filePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _filePath, overwrite: true);
        }

        public void Reset()
        {
            if (File.Exists(_filePath))
            {
                File.Delete(_filePath);
            }
        }
    }
}
