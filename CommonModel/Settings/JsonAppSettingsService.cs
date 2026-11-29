using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CommonModel.Settings
{
    /// <summary>
    /// app-settings.json 的默认实现：原子写、损坏备份、延迟合并保存。
    /// 与主题配置完全分离，互不影响。
    /// <para>默认路径只能来自 <see cref="Common.AppDataPaths.AppSettings"/>；
    /// 构造传入的路径仅用于测试/宿主替换，本类不拼接任何基准目录。</para>
    /// </summary>
    public sealed class JsonAppSettingsService : IAppSettingsService, IAppSettingsDiagnostics, IDisposable
    {
        /// <summary>默认的延迟合并保存等待时间（拖动类高频设置使用）。</summary>
        private static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(400);

        private static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

        private readonly object _sync = new();
        private readonly object _ioLock = new();
        private readonly string _filePath;
        private readonly TimeSpan _debounceDelay;
        private readonly Timer _saveTimer;

        private AppSettingsDocument _document;
        private bool _disposed;

        /// <param name="filePath">配置文件路径；为空时使用 <see cref="Common.AppDataPaths.AppSettings"/>。</param>
        /// <param name="debounceDelay">
        /// 延迟合并保存的等待时间；为空时使用生产默认的 400ms。
        /// 仅供测试或宿主替换，生产调用不要传此参数。
        /// </param>
        public JsonAppSettingsService(string? filePath = null, TimeSpan? debounceDelay = null)
        {
            _filePath = string.IsNullOrWhiteSpace(filePath)
                ? Common.AppDataPaths.AppSettings
                : Path.GetFullPath(filePath);

            _debounceDelay = debounceDelay ?? DefaultDebounceDelay;
            if (_debounceDelay <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(
                    nameof(debounceDelay),
                    _debounceDelay,
                    "延迟保存间隔必须大于零。");

            _document = LoadDocument();
            _saveTimer = new Timer(_ => SavePending(), null, Timeout.Infinite, Timeout.Infinite);
        }

        /// <summary>实际使用的配置文件路径。</summary>
        public string FilePath => _filePath;

        /// <summary>最近一次保存/备份失败的原因；成功时为 null。</summary>
        public Exception? LastError { get; private set; }

        /// <inheritdoc />
        public string? LastBackupFilePath { get; private set; }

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

        public bool SuperInputEnabled
        {
            get
            {
                lock (_sync)
                    return _document.SuperInputEnabled;
            }
        }

        public int SuperInputBottomOffset
        {
            get
            {
                lock (_sync)
                    return _document.SuperInputBottomOffset;
            }
        }

        public int SuperInputMaxCandidates
        {
            get
            {
                lock (_sync)
                    return _document.SuperInputMaxCandidates;
            }
        }

        public bool SuperInputAutoSend
        {
            get
            {
                lock (_sync)
                    return _document.SuperInputAutoSend;
            }
        }

        public void SetSuperInputAutoSend(bool enabled)
        {
            lock (_sync)
            {
                if (_document.SuperInputAutoSend == enabled)
                    return;

                _document.SuperInputAutoSend = enabled;
            }

            // 开关语义：立即落盘，避免不可撤销的自动发送状态因延迟而丢失。
            CommitChange(AppSettingsKeys.SuperInputAutoSend, immediateSave: true);
        }

        public IReadOnlyList<WindowScriptBinding> ScriptPageBindings
        {
            get
            {
                lock (_sync)
                    return _document.ScriptPageBindings.ToArray();
            }
        }

        public bool AddScriptPageBinding(string match, string scriptPageId)
        {
            var normalizedMatch = NormalizeBindingMatch(match);
            var normalizedPageId = NormalizeScriptPageId(scriptPageId);
            if (normalizedMatch is null || normalizedPageId is null)
                return false;

            lock (_sync)
            {
                if (_document.ScriptPageBindings.Count >= ScriptPageBindingLimits.MaxBindings)
                    return false;

                if (FindBindingIndex(_document.ScriptPageBindings, normalizedMatch) >= 0)
                    return false;

                _document.ScriptPageBindings.Add(
                    new WindowScriptBinding(normalizedMatch, normalizedPageId));
            }

            // 绑定编辑走延迟合并保存，由 Save()/Dispose() 兜底。
            CommitChange(AppSettingsKeys.ScriptPageBindings, immediateSave: false);
            return true;
        }

        public bool ReplaceScriptPageBinding(string match, string scriptPageId)
        {
            var normalizedMatch = NormalizeBindingMatch(match);
            var normalizedPageId = NormalizeScriptPageId(scriptPageId);
            if (normalizedMatch is null || normalizedPageId is null)
                return false;

            lock (_sync)
            {
                var index = FindBindingIndex(_document.ScriptPageBindings, normalizedMatch);
                if (index < 0)
                    return false;

                var existing = _document.ScriptPageBindings[index];
                if (existing.ScriptPageId == normalizedPageId)
                    return true; // 幂等成功：不写盘、不发通知。

                // 保留原 Match 的大小写与列表位置，只替换页标识。
                _document.ScriptPageBindings[index] =
                    existing with { ScriptPageId = normalizedPageId };
            }

            CommitChange(AppSettingsKeys.ScriptPageBindings, immediateSave: false);
            return true;
        }

        public bool RemoveScriptPageBinding(string match)
        {
            var normalizedMatch = NormalizeBindingMatch(match);
            if (normalizedMatch is null)
                return false;

            lock (_sync)
            {
                var index = FindBindingIndex(_document.ScriptPageBindings, normalizedMatch);
                if (index < 0)
                    return false;

                _document.ScriptPageBindings.RemoveAt(index);
            }

            CommitChange(AppSettingsKeys.ScriptPageBindings, immediateSave: false);
            return true;
        }

        public bool ScriptRandomSendFromParent
        {
            get
            {
                lock (_sync)
                    return _document.ScriptRandomSendFromParent;
            }
        }

        public string Language
        {
            get
            {
                lock (_sync)
                    return _document.Language;
            }
        }

        public bool SetLanguage(string language)
        {
            var normalized = NormalizeLanguage(language);
            lock (_sync)
            {
                if (string.Equals(_document.Language, normalized, StringComparison.Ordinal))
                    return false;

                _document.Language = normalized;
            }

            // 语言是重启才生效的开关型设置：立即落盘，避免退出时丢失选择。
            CommitChange(AppSettingsKeys.Language, immediateSave: true);
            return true;
        }

        public bool SetScriptRandomSendFromParent(bool enabled)
        {
            lock (_sync)
            {
                if (_document.ScriptRandomSendFromParent == enabled)
                    return false;

                _document.ScriptRandomSendFromParent = enabled;
            }

            // 开关语义：立即落盘，避免“父目录点击是否发送”的意图因延迟而丢失。
            CommitChange(AppSettingsKeys.ScriptRandomSendFromParent, immediateSave: true);
            return true;
        }

        public void SetSuperInput(
            bool? enabled = null,
            int? bottomOffset = null,
            int? maxCandidates = null)
        {
            List<string>? changedKeys = null;
            // 开关与数值同时变化时，落盘策略以开关为准：立即写盘，不让开关状态挂在延迟队列里。
            // 通知仍报告全部变更键，不做取舍。
            var immediateSave = false;

            lock (_sync)
            {
                if (enabled.HasValue && enabled.Value != _document.SuperInputEnabled)
                {
                    _document.SuperInputEnabled = enabled.Value;
                    (changedKeys ??= new List<string>()).Add(AppSettingsKeys.SuperInputEnabled);
                    immediateSave = true;
                }

                if (bottomOffset.HasValue)
                {
                    var offset = Math.Clamp(
                        bottomOffset.Value,
                        SuperInputLimits.MinBottomOffset,
                        SuperInputLimits.MaxBottomOffset);
                    if (offset != _document.SuperInputBottomOffset)
                    {
                        _document.SuperInputBottomOffset = offset;
                        (changedKeys ??= new List<string>()).Add(AppSettingsKeys.SuperInputBottomOffset);
                    }
                }

                if (maxCandidates.HasValue)
                {
                    var candidates = Math.Clamp(
                        maxCandidates.Value,
                        SuperInputLimits.MinCandidates,
                        SuperInputLimits.MaxCandidates);
                    if (candidates != _document.SuperInputMaxCandidates)
                    {
                        _document.SuperInputMaxCandidates = candidates;
                        (changedKeys ??= new List<string>()).Add(AppSettingsKeys.SuperInputMaxCandidates);
                    }
                }
            }

            if (changedKeys is not null)
            {
                CommitChange(changedKeys, immediateSave);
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

            var changedKeys = new List<string>();
            lock (_sync)
            {
                if (_document.AdsorptionEnabled != document.AdsorptionEnabled)
                {
                    changedKeys.Add(AppSettingsKeys.AdsorptionEnabled);
                }

                if (!_document.AdsorptionWhitelist.SequenceEqual(document.AdsorptionWhitelist) ||
                    !_document.AdsorptionBlacklist.SequenceEqual(document.AdsorptionBlacklist))
                {
                    changedKeys.Add(AppSettingsKeys.AdsorptionFilters);
                }

                if (_document.SuperInputEnabled != document.SuperInputEnabled)
                {
                    changedKeys.Add(AppSettingsKeys.SuperInputEnabled);
                }

                if (_document.SuperInputBottomOffset != document.SuperInputBottomOffset)
                {
                    changedKeys.Add(AppSettingsKeys.SuperInputBottomOffset);
                }

                if (_document.SuperInputMaxCandidates != document.SuperInputMaxCandidates)
                {
                    changedKeys.Add(AppSettingsKeys.SuperInputMaxCandidates);
                }

                if (_document.SuperInputAutoSend != document.SuperInputAutoSend)
                {
                    changedKeys.Add(AppSettingsKeys.SuperInputAutoSend);
                }

                if (!_document.ScriptPageBindings.SequenceEqual(document.ScriptPageBindings))
                {
                    changedKeys.Add(AppSettingsKeys.ScriptPageBindings);
                }

                if (_document.ScriptRandomSendFromParent != document.ScriptRandomSendFromParent)
                {
                    changedKeys.Add(AppSettingsKeys.ScriptRandomSendFromParent);
                }

                if (!string.Equals(_document.Language, document.Language, StringComparison.Ordinal))
                {
                    changedKeys.Add(AppSettingsKeys.Language);
                }

                _document = document;
            }

            if (changedKeys.Count > 0)
            {
                Changed?.Invoke(this, new AppSettingsChangedEventArgs(changedKeys));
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
        /// 单键变更的便捷入口。
        /// </summary>
        private void CommitChange(string key, bool immediateSave)
            => CommitChange(new[] { key }, immediateSave);

        /// <summary>
        /// 供新增设置项复用：更新文档后调用。
        /// 高频/拖动类设置传 <paramref name="immediateSave"/> = false 走延迟合并写；
        /// 开关等低延迟需求传 true 立即落盘。
        /// 一次通知可携带多个变更键，订阅方应遍历 <see cref="AppSettingsChangedEventArgs.Keys"/>。
        /// </summary>
        private void CommitChange(IReadOnlyList<string> keys, bool immediateSave)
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
                    _saveTimer.Change(_debounceDelay, Timeout.InfiniteTimeSpan);
            }

            Changed?.Invoke(this, new AppSettingsChangedEventArgs(keys));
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
            document.ScriptPageBindings = NormalizeBindings(document.ScriptPageBindings);
            document.SuperInputBottomOffset = Math.Clamp(
                document.SuperInputBottomOffset,
                SuperInputLimits.MinBottomOffset,
                SuperInputLimits.MaxBottomOffset);
            document.SuperInputMaxCandidates = Math.Clamp(
                document.SuperInputMaxCandidates,
                SuperInputLimits.MinCandidates,
                SuperInputLimits.MaxCandidates);
            document.Language = NormalizeLanguage(document.Language);

            // 高于当前版本时保持原样；未知字段由扩展数据保留，保存时不丢。
        }

        /// <summary>
        /// 去空白、丢弃空项、忽略大小写去重、单项截断到
        /// <see cref="AdsorptionFilterDefaults.MaxPatternLength"/> 字符，
        /// 每个列表最多保留 <see cref="AdsorptionFilterDefaults.MaxPatterns"/> 条，保持输入顺序。
        /// </summary>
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
                if (trimmed.Length > AdsorptionFilterDefaults.MaxPatternLength)
                    trimmed = trimmed[..AdsorptionFilterDefaults.MaxPatternLength];

                if (!seen.Add(trimmed))
                    continue;

                result.Add(trimmed);
                if (result.Count >= AdsorptionFilterDefaults.MaxPatterns)
                    break;
            }

            return result;
        }

        /// <summary>
        /// 绑定归一化：Match 去空白/截断/忽略大小写去重，页标识去空白且不得为空；
        /// 最多保留 <see cref="ScriptPageBindingLimits.MaxBindings"/> 条，保持输入顺序。
        /// </summary>
        private static List<WindowScriptBinding> NormalizeBindings(
            IEnumerable<WindowScriptBinding>? bindings)
        {
            var result = new List<WindowScriptBinding>();
            if (bindings is null)
                return result;

            foreach (var binding in bindings)
            {
                if (binding is null)
                    continue;

                var match = NormalizeBindingMatch(binding.Match);
                var pageId = NormalizeScriptPageId(binding.ScriptPageId);
                if (match is null || pageId is null)
                    continue;

                if (FindBindingIndex(result, match) >= 0)
                    continue;

                result.Add(new WindowScriptBinding(match, pageId));
                if (result.Count >= ScriptPageBindingLimits.MaxBindings)
                    break;
            }

            return result;
        }

        private static string? NormalizeBindingMatch(string? match)
        {
            if (string.IsNullOrWhiteSpace(match))
                return null;

            var trimmed = match.Trim();
            return trimmed.Length > ScriptPageBindingLimits.MaxMatchLength
                ? trimmed[..ScriptPageBindingLimits.MaxMatchLength]
                : trimmed;
        }

        private static string? NormalizeScriptPageId(string? scriptPageId)
        {
            if (string.IsNullOrWhiteSpace(scriptPageId))
                return null;

            return scriptPageId.Trim();
        }

        /// <summary>
        /// 语言归一化：空值/非法值回落 system；其余规范化为 BCP-47 标签（下划线转连字符、
        /// 大小写/区域名由 <see cref="CultureInfo"/> 校正）。
        /// </summary>
        private static string NormalizeLanguage(string? language)
        {
            if (string.IsNullOrWhiteSpace(language))
                return AppSettingsDocument.SystemLanguage;

            var trimmed = language.Trim().Replace('_', '-');
            if (string.Equals(trimmed, AppSettingsDocument.SystemLanguage, StringComparison.OrdinalIgnoreCase))
                return AppSettingsDocument.SystemLanguage;

            try
            {
                var culture = CultureInfo.GetCultureInfo(trimmed);
                return string.IsNullOrEmpty(culture.Name)
                    ? AppSettingsDocument.SystemLanguage
                    : culture.Name;
            }
            catch (Exception ex) when (ex is CultureNotFoundException or ArgumentException)
            {
                return AppSettingsDocument.SystemLanguage;
            }
        }

        private static int FindBindingIndex(
            IReadOnlyList<WindowScriptBinding> bindings,
            string normalizedMatch)
        {
            for (var i = 0; i < bindings.Count; i++)
            {
                if (string.Equals(bindings[i].Match, normalizedMatch, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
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
                LastBackupFilePath = backupPath;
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
