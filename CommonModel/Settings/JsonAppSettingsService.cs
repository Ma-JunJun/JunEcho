using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CommonModel.Settings
{
    /// <summary>
    /// app-settings.json 的默认实现：原子写、损坏备份、延迟合并保存。
    /// 与主题配置完全分离，互不影响。
    /// </summary>
    public sealed class JsonAppSettingsService : IAppSettingsService, IDisposable
    {
        /// <summary>延迟合并保存的等待时间（拖动类高频设置使用）。</summary>
        private const int DebounceMilliseconds = 400;

        private static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

        private readonly object _sync = new();
        private readonly object _ioLock = new();
        private readonly string _filePath;
        private readonly Timer _saveTimer;

        private AppSettingsDocument _document;
        private bool _disposed;

        /// <param name="filePath">配置文件路径；为空时使用 <see cref="Common.AppDataPaths.AppSettings"/>。</param>
        public JsonAppSettingsService(string? filePath = null)
        {
            _filePath = string.IsNullOrWhiteSpace(filePath)
                ? Common.AppDataPaths.AppSettings
                : Path.GetFullPath(filePath);

            _document = LoadDocument();
            _saveTimer = new Timer(_ => SavePending(), null, Timeout.Infinite, Timeout.Infinite);
        }

        /// <summary>实际使用的配置文件路径。</summary>
        public string FilePath => _filePath;

        /// <summary>最近一次保存/备份失败的原因；成功时为 null。</summary>
        public Exception? LastError { get; private set; }

        public bool AdsorptionEnabled
        {
            get
            {
                lock (_sync)
                    return _document.AdsorptionEnabled;
            }
            set
            {
                lock (_sync)
                {
                    if (_document.AdsorptionEnabled == value)
                        return;

                    _document.AdsorptionEnabled = value;
                }

                // 开关语义：立即落盘，避免退出/断电时丢设置。
                CommitChange(AppSettingsKeys.AdsorptionEnabled, immediateSave: true);
            }
        }

        public IReadOnlyList<string> AdsorptionWhitelist
        {
            get
            {
                lock (_sync)
                    return _document.AdsorptionWhitelist.ToArray();
            }
        }

        public IReadOnlyList<string> AdsorptionBlacklist
        {
            get
            {
                lock (_sync)
                    return _document.AdsorptionBlacklist.ToArray();
            }
        }

        public void SetAdsorptionFilters(
            IReadOnlyCollection<string>? whitelist = null,
            IReadOnlyCollection<string>? blacklist = null)
        {
            bool changed;
            lock (_sync)
            {
                var white = whitelist is null
                    ? _document.AdsorptionWhitelist
                    : NormalizePatterns(whitelist);
                var black = blacklist is null
                    ? _document.AdsorptionBlacklist
                    : NormalizePatterns(blacklist);

                changed = !white.SequenceEqual(_document.AdsorptionWhitelist)
                    || !black.SequenceEqual(_document.AdsorptionBlacklist);

                _document.AdsorptionWhitelist = white;
                _document.AdsorptionBlacklist = black;
            }

            if (changed)
            {
                // 条目编辑属高频操作，走延迟合并保存。
                CommitChange(AppSettingsKeys.AdsorptionFilters, immediateSave: false);
            }
        }

        public event EventHandler<AppSettingsChangedEventArgs>? Changed;

        public void Save()
        {
            lock (_sync)
                ObjectDisposedException.ThrowIf(_disposed, this);

            Persist();
        }

        public void Reload()
        {
            lock (_sync)
                ObjectDisposedException.ThrowIf(_disposed, this);

            _saveTimer.Change(Timeout.Infinite, Timeout.Infinite);

            var document = LoadDocument();

            bool enabledChanged;
            bool filtersChanged;
            lock (_sync)
            {
                enabledChanged = _document.AdsorptionEnabled != document.AdsorptionEnabled;
                filtersChanged = !_document.AdsorptionWhitelist.SequenceEqual(document.AdsorptionWhitelist)
                    || !_document.AdsorptionBlacklist.SequenceEqual(document.AdsorptionBlacklist);
                _document = document;
            }

            if (enabledChanged)
            {
                Changed?.Invoke(this, new AppSettingsChangedEventArgs(AppSettingsKeys.AdsorptionEnabled));
            }
            else if (filtersChanged)
            {
                Changed?.Invoke(this, new AppSettingsChangedEventArgs(AppSettingsKeys.AdsorptionFilters));
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
            }

            // 停掉延迟保存并落盘一次，避免退出时丢掉尚未写入的改动。
            _saveTimer.Change(Timeout.Infinite, Timeout.Infinite);
            try
            {
                Save();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LastError = ex;
            }

            lock (_sync)
                _disposed = true;

            _saveTimer.Dispose();
        }

        /// <summary>
        /// 供新增设置项复用：更新文档后调用。
        /// 高频/拖动类设置传 <paramref name="immediateSave"/> = false 走延迟合并写；
        /// 开关等低延迟需求传 true 立即落盘。
        /// </summary>
        private void CommitChange(string key, bool immediateSave)
        {
            if (immediateSave)
            {
                try
                {
                    Persist();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    LastError = ex;
                }
            }
            else
            {
                lock (_sync)
                    _saveTimer.Change(DebounceMilliseconds, Timeout.Infinite);
            }

            Changed?.Invoke(this, new AppSettingsChangedEventArgs(key));
        }

        private void SavePending()
        {
            try
            {
                Persist();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                LastError = ex;
            }
        }

        private AppSettingsDocument LoadDocument()
        {
            try
            {
                if (!File.Exists(_filePath))
                    return new AppSettingsDocument();

                var json = File.ReadAllText(_filePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    TryBackupUnreadableFile();
                    return new AppSettingsDocument();
                }

                var document = JsonSerializer.Deserialize<AppSettingsDocument>(json, SerializerOptions);
                if (document is null)
                {
                    TryBackupUnreadableFile();
                    return new AppSettingsDocument();
                }

                Normalize(document);
                return document;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                TryBackupUnreadableFile();
                return new AppSettingsDocument();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 读取失败一律回落默认 true，绝不因设置读取失败关闭吸附。
                LastError = ex;
                return new AppSettingsDocument();
            }
        }

        private static void Normalize(AppSettingsDocument document)
        {
            if (document.SchemaVersion <= 0)
            {
                document.SchemaVersion = AppSettingsDocument.CurrentSchemaVersion;
            }

            document.AdsorptionWhitelist = NormalizePatterns(document.AdsorptionWhitelist);
            document.AdsorptionBlacklist = NormalizePatterns(document.AdsorptionBlacklist);

            // 高于当前版本时保持原样；未知字段由扩展数据保留，保存时不丢。
        }

        /// <summary>去空白、忽略大小写去重，保持输入顺序。</summary>
        private static List<string> NormalizePatterns(IEnumerable<string>? patterns)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            if (patterns is null)
                return result;

            foreach (var pattern in patterns)
            {
                if (string.IsNullOrWhiteSpace(pattern))
                    continue;

                var trimmed = pattern.Trim();
                if (seen.Add(trimmed))
                    result.Add(trimmed);
            }

            return result;
        }

        /// <summary>
        /// 串行化"序列化 + 原子写"，避免并发保存互相覆盖。
        /// </summary>
        private void Persist()
        {
            lock (_ioLock)
            {
                string json;
                lock (_sync)
                    json = JsonSerializer.Serialize(_document, SerializerOptions);

                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var tempPath = _filePath + ".tmp";
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(flushToDisk: true);
                }

                File.Move(tempPath, _filePath, overwrite: true);
            }
        }

        /// <summary>
        /// 把不可读的配置改名保留为 <c>app-settings.yyyyMMdd-HHmmss.bak</c>；
        /// 重名时追加 -1、-2 等序号。失败只记录，不阻断加载。
        /// </summary>
        private void TryBackupUnreadableFile()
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
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LastError = ex;
            }
        }

        private static JsonSerializerOptions CreateSerializerOptions()
        {
            return new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true,
                WriteIndented = true,
                AllowTrailingCommas = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            };
        }
    }
}
