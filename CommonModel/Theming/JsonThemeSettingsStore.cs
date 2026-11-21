using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CommonModel.Theming
{
    /// <summary>
    /// 默认的 JSON 单文件持久化实现（主模块提供，保证设置页开箱可用）。
    /// 配置层如需更复杂的迁移/备份，可实现同一接口并在 DI 中替换。
    /// <para>默认路径只能来自 <see cref="ThemePaths.SettingsFile"/>；
    /// 构造传入的路径仅用于测试/宿主替换，本类不拼接任何基准目录。</para>
    /// </summary>
    public sealed class JsonThemeSettingsStore : IThemeSettingsStore, IThemeSettingsStoreDiagnostics
    {
        private readonly string _filePath;

        public JsonThemeSettingsStore(string? filePath = null)
        {
            _filePath = string.IsNullOrWhiteSpace(filePath) ? ThemePaths.SettingsFile : filePath;
        }

        /// <summary>实际使用的配置文件路径。</summary>
        public string FilePath => _filePath;

        /// <summary>最近一次加载的结果，包含是否发生回退/部分恢复。</summary>
        public ThemeLoadReport LastLoadReport { get; private set; } = new();

        public ThemeProfileDocument Load()
        {
            var report = new ThemeLoadReport();

            if (!File.Exists(_filePath))
            {
                LastLoadReport = report;
                return ThemeCatalog.CreateDefaultDocument();
            }

            string json;
            try
            {
                json = File.ReadAllText(_filePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                report.AddError($"读取主题配置失败：{ex.Message}");
                report.FellBackToDefaults = true;
                LastLoadReport = report;
                return ThemeCatalog.CreateDefaultDocument();
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                report.AddError("主题配置为空。");
                TryBackupUnreadableFile(report);
                report.FellBackToDefaults = true;
                LastLoadReport = report;
                return ThemeCatalog.CreateDefaultDocument();
            }

            ThemeProfileDocument? document = null;
            var parseFailed = false;
            try
            {
                document = ThemeJson.Deserialize<ThemeProfileDocument>(json);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                report.AddError($"主题配置解析失败：{ex.Message}");
                parseFailed = true;
            }

            if (!parseFailed && IsStructurallyValid(document))
            {
                NormalizeLoadedDocument(document!, report);
                LastLoadReport = report;
                return document!;
            }

            if (!parseFailed)
            {
                report.AddError("主题配置结构不完整（缺少有效 profiles）。");
            }

            // 无法整体解析时先保留原文件，避免后续保存覆盖掉仅存的数据。
            TryBackupUnreadableFile(report);

            // 尽量按现有 schema 逐套皮肤恢复，坏掉的条目单独跳过。
            var recovered = TrySalvageProfiles(json, report);
            if (recovered is not null && recovered.Profiles.Count > 0)
            {
                report.PartiallyRecovered = true;
                NormalizeLoadedDocument(recovered, report);
                LastLoadReport = report;
                return recovered;
            }

            report.FellBackToDefaults = true;
            LastLoadReport = report;
            return ThemeCatalog.CreateDefaultDocument();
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

            LastLoadReport = new ThemeLoadReport();
        }

        private static bool IsStructurallyValid(ThemeProfileDocument? document)
            => document is not null &&
               document.Profiles is { Count: > 0 } &&
               document.Profiles.All(profile => profile is not null);

        /// <summary>
        /// 从原始 JSON 中逐套恢复皮肤；单套失败不影响其它皮肤。
        /// </summary>
        private static ThemeProfileDocument? TrySalvageProfiles(string json, ThemeLoadReport report)
        {
            JsonNode? root;
            try
            {
                root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip
                });
            }
            catch (JsonException ex)
            {
                report.AddError($"主题配置不是合法 JSON，无法恢复任何皮肤：{ex.Message}");
                return null;
            }

            if (root is not JsonObject rootObject)
            {
                report.AddError("主题配置根节点不是对象，无法恢复。");
                return null;
            }

            if (!rootObject.TryGetPropertyValue("profiles", out var profilesNode) ||
                profilesNode is not JsonArray profilesArray)
            {
                report.AddError("主题配置缺少 profiles 数组，无法部分恢复。");
                return null;
            }

            var document = new ThemeProfileDocument();

            if (rootObject.TryGetPropertyValue("schemaVersion", out var versionNode) &&
                versionNode is JsonValue versionValue &&
                versionValue.TryGetValue<int>(out var version))
            {
                document.SchemaVersion = version;
            }

            if (rootObject.TryGetPropertyValue("activeProfileId", out var activeNode) &&
                activeNode is JsonValue activeValue &&
                activeValue.TryGetValue<string>(out var activeId))
            {
                document.ActiveProfileId = activeId;
            }

            foreach (var profileNode in profilesArray)
            {
                if (profileNode is null)
                {
                    report.AddError("有一套皮肤为空，已跳过。");
                    continue;
                }

                try
                {
                    var profile = profileNode.Deserialize<ThemeProfile>(ThemeJson.Options);
                    if (profile is null)
                    {
                        report.AddError("有一套皮肤为空，已跳过。");
                        continue;
                    }

                    document.Profiles.Add(profile);
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException)
                {
                    report.AddError($"有一套皮肤无法恢复，已跳过：{ex.Message}");
                }
            }

            return document;
        }

        private static void NormalizeLoadedDocument(ThemeProfileDocument document, ThemeLoadReport report)
        {
            report.SchemaVersion = document.SchemaVersion;

            if (document.SchemaVersion <= 0)
            {
                report.AddWarning(
                    $"配置缺少有效的 schemaVersion（{document.SchemaVersion}），已按 " +
                    $"{ThemeProfileDocument.CurrentSchemaVersion} 处理。");
                document.SchemaVersion = ThemeProfileDocument.CurrentSchemaVersion;
            }
            else if (document.SchemaVersion > ThemeProfileDocument.CurrentSchemaVersion)
            {
                report.AddWarning(
                    $"配置版本 {document.SchemaVersion} 高于当前程序支持的 " +
                    $"{ThemeProfileDocument.CurrentSchemaVersion}，将按当前结构读取；" +
                    "未知字段可能无法保留。");
            }

            if (!string.IsNullOrWhiteSpace(document.ActiveProfileId) &&
                document.Find(document.ActiveProfileId) is null)
            {
                report.AddWarning(
                    $"activeProfileId \"{document.ActiveProfileId}\" 不存在，将回退到第一套皮肤。");
            }
        }

        /// <summary>
        /// 把不可读的配置改名保留为 <c>theme.yyyyMMdd-HHmmss.bak</c>；
        /// 重名时追加 -1、-2 等序号。失败只记录，不阻断加载。
        /// </summary>
        private void TryBackupUnreadableFile(ThemeLoadReport report)
        {
            try
            {
                var directory = Path.GetDirectoryName(_filePath) ?? string.Empty;
                var baseName = Path.GetFileNameWithoutExtension(_filePath);
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var backupPath = Path.Combine(directory, $"{baseName}.{stamp}.bak");

                var index = 1;
                while (File.Exists(backupPath))
                {
                    backupPath = Path.Combine(directory, $"{baseName}.{stamp}-{index++}.bak");
                }

                File.Move(_filePath, backupPath);
                report.CorruptFileBackedUp = true;
                report.BackupFilePath = backupPath;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                report.AddError($"无法备份损坏的主题配置：{ex.Message}");
            }
        }
    }
}
