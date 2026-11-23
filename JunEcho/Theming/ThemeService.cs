using System;
using System.Linq;

using CommonModel.Theming;

namespace JunEcho.Theming
{
    /// <summary>
    /// 主题引擎实现。持有当前皮肤与皮肤文档，负责调用持久化并广播变更。
    /// </summary>
    public sealed class ThemeService : IThemeService
    {
        private readonly IThemeSettingsStore _store;
        private readonly IThemeProfileExchange _exchange;
        private ThemeProfileDocument _document;
        private ThemeProfile _active;

        public ThemeService(IThemeSettingsStore store, IThemeProfileExchange exchange)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _exchange = exchange ?? throw new ArgumentNullException(nameof(exchange));
            _document = ThemeCatalog.CreateDefaultDocument();
            _active = _document.ActiveOrDefault().Clone();
        }

        public ThemeProfileDocument Document => _document;

        public ThemeProfile ActiveProfile => _active;

        public event EventHandler? ThemeChanged;

        public void Load()
        {
            _document = _store.Load();

            // 旧配置文件可能缺少新增作用域条目，加载时统一补齐。
            foreach (var profile in _document.Profiles)
            {
                // 旧页面键（如 page.custom）在内存中归并到规范键（page.script），只做这一次。
                var mergeNotes = ThemeLegacyMerge.MergeLegacyPageScopes(profile);
                if (mergeNotes.Count > 0)
                {
                    foreach (var note in mergeNotes)
                    {
                        System.Diagnostics.Debug.WriteLine(note);
                        if (_store is IThemeSettingsStoreDiagnostics diagnostics)
                        {
                            diagnostics.LastLoadReport.AddWarning(note);
                        }
                    }
                }

                ThemeCatalog.EnsureScopes(profile);

                // 补齐空条目：旧皮肤缺少模块新增键时补默认值，已有样式一律不动。
                ThemeCatalog.ApplyRegisteredDefaults(
                    profile,
                    ThemeCatalog.GetPreset(profile.Id),
                    fillEmptyOnly: true);
            }

            _active = _document.ActiveOrDefault().Clone();
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Preview(ThemeProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ThemeCatalog.EnsureScopes(profile);
            _active = profile.Clone();
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Commit(ThemeProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ThemeCatalog.EnsureScopes(profile);

            _document.Upsert(profile.Clone());
            _document.ActiveProfileId = profile.Id;
            _active = profile.Clone();
            _store.Save(_document);
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SelectProfile(string profileId)
        {
            var profile = _document.Find(profileId);
            if (profile is null)
            {
                return;
            }

            _document.ActiveProfileId = profile.Id;
            ThemeCatalog.EnsureScopes(profile);
            _active = profile.Clone();
            _store.Save(_document);
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        public bool DeleteProfile(string profileId)
        {
            var profile = _document.Find(profileId);
            if (profile is null)
            {
                return false;
            }

            var wasActive = string.Equals(_document.ActiveProfileId, profile.Id, StringComparison.OrdinalIgnoreCase);
            _document.Profiles.Remove(profile);

            if (wasActive)
            {
                var fallback = _document.Find("dark") ?? _document.Profiles.FirstOrDefault();
                if (fallback is null)
                {
                    fallback = ThemeCatalog.CreateDefaultProfile();
                    _document.Profiles.Add(fallback);
                }

                ThemeCatalog.EnsureScopes(fallback);
                _document.ActiveProfileId = fallback.Id;
                _active = fallback.Clone();
            }

            _store.Save(_document);
            ThemeChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public string ExportProfile(string profileId, string targetFilePath)
        {
            var profile = _document.Find(profileId);
            if (profile is null)
            {
                throw new ArgumentException($"皮肤不存在：{profileId}", nameof(profileId));
            }

            _exchange.Export(profile, targetFilePath);
            return targetFilePath;
        }

        public ThemeProfile ImportProfile(string sourceFilePath)
        {
            var imported = _exchange.Import(sourceFilePath);
            ThemeCatalog.EnsureScopes(imported);

            _document.Upsert(imported);
            _document.ActiveProfileId = imported.Id;
            _active = imported.Clone();
            _store.Save(_document);
            ThemeChanged?.Invoke(this, EventArgs.Empty);
            return imported.Clone();
        }

        public void RestoreDefaults()        {
            _document = ThemeCatalog.CreateDefaultDocument();
            _active = _document.ActiveOrDefault().Clone();
            _store.Reset();
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        public ResolvedThemeStyle Resolve(string? regionKey = null, string? controlKey = null, string? controlTypeKey = null)
            => ThemeResolver.Resolve(
                _active,
                regionKey,
                controlKey,
                controlTypeKey,
                includeWindowLayer: !ThemeKeys.IsOverlay(regionKey));

        public ResolvedWindowStyle ResolveWindow() => ThemeResolver.ResolveWindow(_active);
    }
}
