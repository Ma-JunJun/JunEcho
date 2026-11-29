using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

using CommonModel.Common.Enums;
using CommonModel.Common.Navigation;
using CommonModel.Theming;
using CommonModel.Settings;
using CommonModel.Utility;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using JunEcho.Localization;
using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.Threading;

using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

using Windows.UI;

namespace JunEcho.ViewModel.Pages
{
    /// <summary>窗口背景格式选项。</summary>
    public sealed record SettingsSurfaceOption(ThemeSurfaceKind Kind, string Name);

    /// <summary>皮肤下拉的显示项：显示名可本地化，持久化的 ThemeProfile.Name 不变。</summary>
    public sealed record SettingsProfileOption(ThemeProfile Profile, string DisplayName);

    /// <summary>字重选项。</summary>
    public sealed record SettingsWeightOption(int Value, string Name);

    /// <summary>设置页中可编辑的作用域（全局/窗口/区域/控件）。</summary>
    public sealed record SettingsScopeOption(string Key, string DisplayName, bool IsRegion);

    /// <summary>窗口绑定里可选的话术页。</summary>
    public sealed record SettingsScriptPageOption(string Id, string Name);

    /// <summary>
    /// 窗口绑定列表中的一行：匹配文字与目标话术页。
    /// 选中项为空表示原话术页已不存在，用户可在行内直接重新选页。
    /// </summary>
    public sealed partial class SettingsScriptPageBindingRow : ObservableObject
    {
        private readonly Action<SettingsScriptPageBindingRow, SettingsScriptPageOption> _replace;
        private bool _suppress;

        public SettingsScriptPageBindingRow(
            string match,
            string scriptPageId,
            IReadOnlyList<SettingsScriptPageOption> options,
            Action<SettingsScriptPageBindingRow, SettingsScriptPageOption> replace)
        {
            Match = match;
            ScriptPageId = scriptPageId;
            Options = options;
            _replace = replace;

            _suppress = true;
            SelectedPage = FindOption(scriptPageId);
            _suppress = false;
        }

        /// <summary>匹配文字（进程名或窗口标题的一部分）。</summary>
        public string Match { get; }

        /// <summary>当前绑定的话术页标识。</summary>
        public string ScriptPageId { get; private set; }

        /// <summary>可选话术页。</summary>
        public IReadOnlyList<SettingsScriptPageOption> Options { get; }

        /// <summary>当前话术页；为空表示已失效。</summary>
        [ObservableProperty]
        private SettingsScriptPageOption? _selectedPage;

        /// <summary>原话术页是否已不存在。</summary>
        public bool IsMissing => SelectedPage is null;

        /// <summary>失效提示是否显示。</summary>
        public Visibility MissingVisibility => IsMissing ? Visibility.Visible : Visibility.Collapsed;

        partial void OnSelectedPageChanged(SettingsScriptPageOption? value)
        {
            OnPropertyChanged(nameof(IsMissing));
            OnPropertyChanged(nameof(MissingVisibility));

            if (_suppress || value is null)
            {
                return;
            }

            _replace(this, value);
        }

        /// <summary>换页成功后同步行内记录（不再回调）。</summary>
        internal void ApplyPage(SettingsScriptPageOption page)
        {
            _suppress = true;
            SelectedPage = page;
            _suppress = false;
            ScriptPageId = page.Id;
            OnPropertyChanged(nameof(IsMissing));
            OnPropertyChanged(nameof(MissingVisibility));
        }

        /// <summary>换页失败时回到已保存的选择。</summary>
        internal void RestoreSavedSelection()
        {
            _suppress = true;
            SelectedPage = FindOption(ScriptPageId);
            _suppress = false;
            OnPropertyChanged(nameof(IsMissing));
            OnPropertyChanged(nameof(MissingVisibility));
        }

        private SettingsScriptPageOption? FindOption(string id)
            => Options.FirstOrDefault(o => string.Equals(o.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 单个颜色槽位的编辑模型。直接读写所属作用域的 ThemeStyleOverride：
    /// 选择颜色即写入覆盖，取消“覆盖”即回到继承。
    /// </summary>
    public sealed partial class ColorSlotEditor : ObservableObject
    {
        private readonly ThemeStyleOverride _owner;
        private readonly Action _onChanged;
        private bool _suppress;

        public ColorSlotEditor(
            ThemeColorSlot slot,
            string name,
            ThemeStyleOverride owner,
            string? effectiveHex,
            bool isOverridden,
            string layerText,
            Action onChanged)
        {
            Slot = slot;
            Name = name;
            LayerText = layerText;
            _owner = owner;
            _onChanged = onChanged;

            _suppress = true;
            Color = ThemeBrushes.ToColor(effectiveHex) ?? Microsoft.UI.Colors.Transparent;
            IsOverridden = isOverridden;
            _suppress = false;
        }

        /// <summary>槽位。</summary>
        public ThemeColorSlot Slot { get; }

        /// <summary>槽位显示名。</summary>
        public string Name { get; }

        /// <summary>当前有效值的来源层级显示文本。</summary>
        public string LayerText { get; }

        /// <summary>当前颜色（选中色或继承色）。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Hex))]
        [NotifyPropertyChangedFor(nameof(SwatchBrush))]
        private Color _color;

        /// <summary>是否在本作用域覆盖该槽位。</summary>
        [ObservableProperty]
        private bool _isOverridden;

        /// <summary>#AARRGGBB 文本。</summary>
        public string Hex => ThemeBrushes.ToHex(Color);

        /// <summary>色块画刷。</summary>
        public SolidColorBrush SwatchBrush => new(Color);

        partial void OnColorChanged(Color value)
        {
            if (_suppress)
            {
                return;
            }

            _owner.SetColor(Slot, ThemeBrushes.ToHex(value));
            if (!IsOverridden)
            {
                _suppress = true;
                IsOverridden = true;
                _suppress = false;
            }
            _onChanged();
        }

        partial void OnIsOverriddenChanged(bool value)
        {
            if (_suppress)
            {
                return;
            }

            if (value)
            {
                _owner.SetColor(Slot, ThemeBrushes.ToHex(Color));
            }
            else
            {
                _owner.RemoveColor(Slot);
            }
            _onChanged();
        }
    }

    /// <summary>
    /// 公共配色编辑模型：面向普通用户的六个语义色，直接写全局层；
    /// 背景色同时同步到窗口层，保证“一套配色全局生效”。
    /// </summary>
    public sealed partial class PublicColorEditor : ObservableObject
    {
        private readonly ThemeProfile _profile;
        private readonly Action _onChanged;
        private bool _suppress;

        public PublicColorEditor(
            ThemeColorSlot slot,
            string name,
            string? effectiveHex,
            ThemeProfile profile,
            Action onChanged)
        {
            Slot = slot;
            Name = name;
            _profile = profile;
            _onChanged = onChanged;

            _suppress = true;
            Color = ThemeBrushes.ToColor(effectiveHex) ?? Microsoft.UI.Colors.Transparent;
            _suppress = false;
        }

        /// <summary>对应的颜色槽位。</summary>
        public ThemeColorSlot Slot { get; }

        /// <summary>面向用户的通俗名称。</summary>
        public string Name { get; }

        /// <summary>当前颜色。</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Hex))]
        [NotifyPropertyChangedFor(nameof(SwatchBrush))]
        private Color _color;

        /// <summary>#AARRGGBB 文本。</summary>
        public string Hex => ThemeBrushes.ToHex(Color);

        /// <summary>色块画刷。</summary>
        public SolidColorBrush SwatchBrush => new(Color);

        partial void OnColorChanged(Color value)
        {
            if (_suppress)
            {
                return;
            }

            var hex = ThemeBrushes.ToHex(value);
            _profile.Global.SetColor(Slot, hex);
            if (Slot == ThemeColorSlot.Background)
            {
                _profile.Window.SetColor(ThemeColorSlot.Background, hex);
            }

            _onChanged();
        }
    }

    /// <summary>
    /// 预置配色方案的展示模型：提供缩略色块与选中态。
    /// </summary>
    public sealed partial class PalettePresetOption : ObservableObject
    {
        public PalettePresetOption(ThemePalettePreset preset, string displayName)
        {
            Preset = preset;
            Name = displayName;
            BackgroundBrush = ToPreviewBrush(preset.Colors[ThemeColorSlot.Background]);
            PrimaryBrush = ToPreviewBrush(preset.Colors[ThemeColorSlot.SelectedBackground]);
            AccentBrush = ToPreviewBrush(preset.Colors[ThemeColorSlot.Accent]);
            ForegroundBrush = ToPreviewBrush(preset.Colors[ThemeColorSlot.Foreground]);
        }

        /// <summary>方案数据。</summary>
        public ThemePalettePreset Preset { get; }

        public string Name { get; }

        public SolidColorBrush BackgroundBrush { get; }

        public SolidColorBrush PrimaryBrush { get; }

        public SolidColorBrush AccentBrush { get; }

        public SolidColorBrush ForegroundBrush { get; }

        [ObservableProperty]
        private bool _isSelected;

        public Visibility SelectedVisibility => IsSelected ? Visibility.Visible : Visibility.Collapsed;

        partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(SelectedVisibility));

        /// <summary>缩略图用不透明色，避免半透明色在卡片上过淡、方案之间难以区分。</summary>
        private static SolidColorBrush ToPreviewBrush(string hex)
        {
            var color = ThemeBrushes.ToColor(hex) ?? Microsoft.UI.Colors.Transparent;
            return new SolidColorBrush(Color.FromArgb(255, color.R, color.G, color.B));
        }
    }

    /// <summary>字体下拉项：显示名用本地化名称，Family 用于按自身字体渲染该行。</summary>
    public sealed class FontFamilyOption
    {
        public FontFamilyOption(FontFamilyInfo info)
        {
            Info = info;
            Family = new FontFamily(info.FamilyName);
        }

        public FontFamilyInfo Info { get; }

        public string FamilyName => Info.FamilyName;

        public string DisplayName => Info.DisplayName;

        public FontFamily Family { get; }
    }

    /// <summary>
    /// 设置页 ViewModel：皮肤管理、窗口背景、控件级颜色、字体与实时预览。
    /// 只通过 IThemeService / ThemeResolver / ThemeCatalog 与主题引擎对接。
    /// </summary>
    public sealed partial class SettingsPageVM : ObservableObject, IDetachable
    {
        private bool _detached;

        private const string CustomScopePrefix = "control.";
        private const int DefaultWeight = 400;

        private readonly IThemeService _theme;
        private readonly IThemeBackgroundLibrary _backgrounds;
        private readonly IFontCatalogService _fontCatalog;
        private readonly ILocalizationService _localization;
        private readonly IAppSettingsService? _settings;
        private readonly IWindowAdsorptionService? _adsorption;
        private readonly INotificationService? _notifications;
        private readonly IScriptService? _scripts;
        private readonly DispatcherQueue? _dispatcher;
        private readonly DebounceTimer _previewTimer;

        private ThemeProfile _profile = ThemeCatalog.CreateDefaultProfile();
        private bool _syncing;
        private bool _languageSyncing;
        private bool _initialized;
        private bool _fontsLoaded;
        private List<FontFamilyOption> _allFonts = new();

        public SettingsPageVM(
            IThemeService theme,
            IThemeBackgroundLibrary backgrounds,
            IFontCatalogService fontCatalog,
            ILocalizationService localization,
            IAppSettingsService? settings = null,
            IWindowAdsorptionService? adsorption = null,
            INotificationService? notifications = null,
            IScriptService? scripts = null)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _backgrounds = backgrounds ?? throw new ArgumentNullException(nameof(backgrounds));
            _fontCatalog = fontCatalog ?? throw new ArgumentNullException(nameof(fontCatalog));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
            _fontQuery = _localization.Get("SettingsPage_DefaultFont");
            _settings = settings;
            _adsorption = adsorption;
            _notifications = notifications;
            _scripts = scripts;

            _syncing = true;
            try
            {
                _settings?.Reload();
                AdsorptionEnabled = _settings?.AdsorptionEnabled ?? true;
                ScriptRandomSendFromParent = _settings?.ScriptRandomSendFromParent ?? false;
                SuperInputEnabled = _settings?.SuperInputEnabled ?? false;
                SuperInputBottomOffset = _settings?.SuperInputBottomOffset ?? SuperInputLimits.DefaultBottomOffset;
                SuperInputMaxCandidates = _settings?.SuperInputMaxCandidates ?? SuperInputLimits.DefaultCandidates;
                SuperInputAutoSend = _settings?.SuperInputAutoSend ?? false;
            }
            catch
            {
                // 读取失败时按默认“开”展示，不影响页面。
                AdsorptionEnabled = true;
            }
            finally
            {
                _syncing = false;
            }

            InitializeLanguageChoices();
            LoadAdsorptionFilters();
            _dispatcher = UiThread.Capture();
            _previewTimer = new DebounceTimer(80, ApplyPreview);

            foreach (var kind in Enum.GetValues<ThemeSurfaceKind>())
            {
                SurfaceOptions.Add(new SettingsSurfaceOption(kind, GetSurfaceName(kind)));
            }

            foreach (var preset in ThemeCatalog.PalettePresets)
            {
                PalettePresets.Add(new PalettePresetOption(preset, GetPaletteName(preset)));
            }

            for (var weight = 100; weight <= 900; weight += 100)
            {
                WeightOptions.Add(new SettingsWeightOption(weight, ThemeJson.WeightToText(weight)));
            }

            Scopes.Add(new SettingsScopeOption(ThemeKeys.Global, _localization.Get("SettingsPage_ScopeGlobal"), true));
            Scopes.Add(new SettingsScopeOption(ThemeKeys.Window, _localization.Get("SettingsPage_ScopeWindow"), true));
            foreach (var region in ThemeCatalog.DefaultRegions)
            {
                Scopes.Add(new SettingsScopeOption(
                    region.Key,
                    _localization.Format("SettingsPage_ScopeRegion", GetScopeDisplayName(region)),
                    true));
            }
            foreach (var control in ThemeCatalog.DefaultControls)
            {
                Scopes.Add(new SettingsScopeOption(
                    control.Key,
                    _localization.Format("SettingsPage_ScopeControl", GetScopeDisplayName(control)),
                    false));
            }

            LoadFromSaved();
            _initialized = true;
        }

        /// <summary>按当前设置选择语言项；初始化期间不触发保存。</summary>
        private void InitializeLanguageChoices()
        {
            _languageSyncing = true;
            try
            {
                LanguageChoices.Clear();
                foreach (var choice in _localization.LanguageChoices)
                {
                    LanguageChoices.Add(choice);
                }

                var stored = _settings?.Language ?? AppSettingsDocument.SystemLanguage;
                SelectedLanguage =
                    LanguageChoices.FirstOrDefault(choice =>
                        string.Equals(choice.Value, stored, StringComparison.OrdinalIgnoreCase))
                    ?? LanguageChoices.FirstOrDefault(choice =>
                        string.Equals(choice.Value, _localization.CurrentLanguage, StringComparison.OrdinalIgnoreCase))
                    ?? LanguageChoices.FirstOrDefault(choice =>
                        string.Equals(choice.Value, AppSettingsDocument.SystemLanguage, StringComparison.OrdinalIgnoreCase));
            }
            finally
            {
                _languageSyncing = false;
            }
        }

        /// <summary>页面退订：停止预览计时器，丢弃待执行回调；可重复调用。</summary>
        public void Detach()
        {
            if (_detached)
            {
                return;
            }

            _detached = true;
            _previewTimer.Dispose();
        }

        /// <summary>皮肤列表（副本，避免直接改动文档对象）。</summary>
        public ObservableCollection<SettingsProfileOption> Profiles { get; } = new();

        /// <summary>语言选项；显示名按当前生效语言解析。</summary>
        public ObservableCollection<LanguageChoice> LanguageChoices { get; } = new();

        /// <summary>窗口背景格式选项。</summary>
        public ObservableCollection<SettingsSurfaceOption> SurfaceOptions { get; } = new();

        /// <summary>字重选项。</summary>
        public ObservableCollection<SettingsWeightOption> WeightOptions { get; } = new();

        /// <summary>可编辑作用域。</summary>
        public ObservableCollection<SettingsScopeOption> Scopes { get; } = new();

        /// <summary>当前作用域的颜色槽位。</summary>
        public ObservableCollection<ColorSlotEditor> Slots { get; } = new();

        /// <summary>公共配色（主流程只暴露六个语义色）。</summary>
        public ObservableCollection<PublicColorEditor> Palette { get; } = new();

        /// <summary>预置配色方案（主流程选择项）。</summary>
        public ObservableCollection<PalettePresetOption> PalettePresets { get; } = new();

        /// <summary>当前皮肤最近一次导出的位置（仅页面内展示）。</summary>
        [ObservableProperty]
        private string _lastExportPath = string.Empty;

        /// <summary>是否已有导出位置可展示。</summary>
        public bool HasLastExportPath => !string.IsNullOrEmpty(LastExportPath);

        /// <summary>是否显示导出位置一行。</summary>
        public Visibility LastExportPathVisibility
            => HasLastExportPath ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>页面内展示的导出位置文本。</summary>
        public string LastExportPathText
            => HasLastExportPath ? _localization.Format("SettingsPage_LastExportPath", LastExportPath) : string.Empty;

        partial void OnLastExportPathChanged(string value)
        {
            OnPropertyChanged(nameof(HasLastExportPath));
            OnPropertyChanged(nameof(LastExportPathVisibility));
            OnPropertyChanged(nameof(LastExportPathText));
        }

        /// <summary>操作结果统一走全局通知；服务不可用时静默丢弃。</summary>
        public void Notify(NoticeLevel level, string title, string message, string dedupeKey)
        {
            _notifications?.Show(new NoticeRequest(
                level,
                message,
                title,
                dedupeKey,
                DedupeMode.Merge,
                Scope: ThemeKeys.Page(PageTag.SETTINGS)));
        }

        /// <summary>当前过滤后的字体建议（供 AutoSuggestBox 使用）。</summary>
        public ObservableCollection<FontFamilyOption> FontSuggestions { get; } = new();

        [ObservableProperty]
        private SettingsProfileOption? _selectedProfile;

        [ObservableProperty]
        private string _profileName = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsImageSurface))]
        [NotifyPropertyChangedFor(nameof(IsGradientSurface))]
        [NotifyPropertyChangedFor(nameof(ImagePanelVisibility))]
        [NotifyPropertyChangedFor(nameof(GradientPanelVisibility))]
        private SettingsSurfaceOption? _selectedSurface;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(WindowOpacityText))]
        [NotifyPropertyChangedFor(nameof(WindowOpacityPercent))]
        private double _windowOpacity = 1d;

        [ObservableProperty]
        private double _cornerRadius = 8d;

        [ObservableProperty]
        private string _backgroundImagePath = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(BackgroundImageOpacityPercent))]
        private double _backgroundImageOpacity = 1d;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(GradientStartBrush))]
        private Color _gradientStartColor;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(GradientEndBrush))]
        private Color _gradientEndColor;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(GradientAngleText))]
        private double _gradientAngle = 90d;

        [ObservableProperty]
        private string _fontFamily = string.Empty;

        [ObservableProperty]
        private string _fontQuery = string.Empty;

        [ObservableProperty]
        private FontFamily _selectedFontFamily = new(ThemeCatalog.CommonFontFamilies[0]);

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(FontUnavailableVisibility))]
        private bool _isFontUnavailable;

        public Visibility FontUnavailableVisibility => IsFontUnavailable ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>窗口自动吸附开关；即时写服务并保存，不参与主题脏标记。</summary>
        [ObservableProperty]
        private bool _adsorptionEnabled = true;

        /// <summary>当前界面语言选项；即时写服务并保存，重启后生效。</summary>
        [ObservableProperty]
        private LanguageChoice? _selectedLanguage;

        /// <summary>语言已保存、需要重启才生效的提示。</summary>
        [ObservableProperty]
        private Visibility _languageRestartHintVisibility = Visibility.Collapsed;

        /// <summary>点击父目录时是否随机发送子目录里的一条话术；即时写服务并保存，不参与主题脏标记。</summary>
        [ObservableProperty]
        private bool _scriptRandomSendFromParent;

        /// <summary>超级输入框总开关。</summary>
        [ObservableProperty]
        private bool _superInputEnabled;

        /// <summary>浮窗相对目标窗口底部的距离，负数向上。</summary>
        [ObservableProperty]
        private double _superInputBottomOffset = SuperInputLimits.DefaultBottomOffset;

        /// <summary>候选条数（3–10）。</summary>
        [ObservableProperty]
        private double _superInputMaxCandidates = SuperInputLimits.DefaultCandidates;

        /// <summary>选中话术上屏后是否立即发送。</summary>
        [ObservableProperty]
        private bool _superInputAutoSend;

        /// <summary>超级输入框板块是否展开（仅界面状态，总开关关闭时强制收起）。</summary>
        [ObservableProperty]
        private bool _superInputExpanded;

        /// <summary>关闭总开关时标题区变淡，提示当前不可展开（开关本身仍可点击）。</summary>
        public double SuperInputHeaderOpacity => SuperInputEnabled ? 1 : 0.6;

        /// <summary>不吸附的窗口过滤项（黑名单）。</summary>
        public ObservableCollection<string> BlacklistEntries { get; } = new();

        /// <summary>仅在这些窗口吸附（白名单，空表示不限制）。</summary>
        public ObservableCollection<string> WhitelistEntries { get; } = new();

        [ObservableProperty]
        private string _newBlacklistEntry = string.Empty;

        [ObservableProperty]
        private string _newWhitelistEntry = string.Empty;

        private bool _filtersLoading;

        /// <summary>新增黑名单条目；留空或重复时忽略。</summary>
        [RelayCommand]
        private void AddBlacklistEntry()
        {
            if (TryAddPattern(BlacklistEntries, NewBlacklistEntry))
            {
                NewBlacklistEntry = string.Empty;
                ApplyAdsorptionFilters();
            }
        }

        /// <summary>移除黑名单条目。</summary>
        [RelayCommand]
        private void RemoveBlacklistEntry(string? entry)
        {
            if (entry is not null && BlacklistEntries.Remove(entry))
            {
                ApplyAdsorptionFilters();
            }
        }

        /// <summary>新增白名单条目；留空或重复时忽略。</summary>
        [RelayCommand]
        private void AddWhitelistEntry()
        {
            if (TryAddPattern(WhitelistEntries, NewWhitelistEntry))
            {
                NewWhitelistEntry = string.Empty;
                ApplyAdsorptionFilters();
            }
        }

        /// <summary>移除白名单条目。</summary>
        [RelayCommand]
        private void RemoveWhitelistEntry(string? entry)
        {
            if (entry is not null && WhitelistEntries.Remove(entry))
            {
                ApplyAdsorptionFilters();
            }
        }

        private static bool TryAddPattern(ObservableCollection<string> target, string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return false;
            }

            var trimmed = candidate.Trim();
            if (target.Any(item => string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            target.Add(trimmed);
            return true;
        }

        private void LoadAdsorptionFilters()
        {
            _filtersLoading = true;
            try
            {
                IReadOnlyList<string> white;
                IReadOnlyList<string> black;
                try
                {
                    white = _settings?.AdsorptionWhitelist ?? _adsorption?.WhitelistPatterns ?? Array.Empty<string>();
                    black = _settings?.AdsorptionBlacklist ?? _adsorption?.BlacklistPatterns ?? AdsorptionFilterDefaults.Blacklist;
                }
                catch
                {
                    white = Array.Empty<string>();
                    black = AdsorptionFilterDefaults.Blacklist;
                }

                WhitelistEntries.Clear();
                foreach (var item in white)
                {
                    WhitelistEntries.Add(item);
                }

                BlacklistEntries.Clear();
                foreach (var item in black)
                {
                    BlacklistEntries.Add(item);
                }
            }
            finally
            {
                _filtersLoading = false;
            }
        }

        /// <summary>写入配置并立即作用于吸附；不标脏、不触发主题预览。</summary>
        private void ApplyAdsorptionFilters()
        {
            if (_filtersLoading)
            {
                return;
            }

            var white = WhitelistEntries.ToArray();
            var black = BlacklistEntries.ToArray();

            try
            {
                _settings?.SetAdsorptionFilters(white, black);
            }
            catch
            {
                // 持久化失败不影响当前会话的过滤规则。
            }

            try
            {
                _adsorption?.SetFilterPatterns(white, black);
            }
            catch
            {
                // 吸附服务未就绪时静默忽略，下次启动会重新应用。
            }
        }

        /// <summary>窗口绑定里可选的话术页。</summary>
        public ObservableCollection<SettingsScriptPageOption> ScriptPageOptions { get; } = new();

        /// <summary>窗口绑定行。</summary>
        public ObservableCollection<SettingsScriptPageBindingRow> ScriptPageBindingRows { get; } = new();

        [ObservableProperty]
        private SettingsScriptPageOption? _newBindingPage;

        [ObservableProperty]
        private string _newBindingMatch = string.Empty;

        /// <summary>设置服务可用时可编辑绑定。</summary>
        public bool CanEditBindings => _settings is not null;

        /// <summary>没有任何绑定时显示空状态。</summary>
        public Visibility BindingEmptyVisibility
            => ScriptPageBindingRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>还没有话术页时显示提示。</summary>
        public Visibility NoScriptPagesVisibility
            => ScriptPageOptions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>加载话术页清单与窗口绑定（进入设置页时调用）。</summary>
        public void LoadScriptPageBindings()
        {
            ScriptPageOptions.Clear();
            if (_scripts is not null)
            {
                try
                {
                    foreach (var title in _scripts.GetTitles())
                    {
                        ScriptPageOptions.Add(new SettingsScriptPageOption(title.PId, title.PDisplayName));
                    }
                }
                catch
                {
                    // 话术页读取失败时按“没有可选页”展示，不影响其他设置。
                }
            }

            if (NewBindingPage is not null &&
                !ScriptPageOptions.Any(o => string.Equals(o.Id, NewBindingPage.Id, StringComparison.OrdinalIgnoreCase)))
            {
                NewBindingPage = null;
            }

            ReloadScriptPageBindingRows();
        }

        /// <summary>新增一条窗口绑定；不标脏、不触发主题预览。</summary>
        [RelayCommand]
        private void AddScriptPageBinding()
        {
            if (_settings is null)
            {
                return;
            }

            var page = NewBindingPage;
            if (page is null)
            {
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_BindingPageMissing_Title"),
                    _localization.Get("SettingsPage_BindingPageMissing_Message"),
                    "settings.binding.page-missing");
                return;
            }

            var match = NewBindingMatch?.Trim() ?? string.Empty;
            if (match.Length == 0)
            {
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_BindingMatchMissing_Title"),
                    _localization.Get("SettingsPage_BindingMatchMissing_Message"),
                    "settings.binding.match-missing");
                return;
            }

            bool added;
            try
            {
                added = _settings.AddScriptPageBinding(match, page.Id);
            }
            catch
            {
                added = false;
            }

            if (!added)
            {
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_BindingAddFailed_Title"),
                    _localization.Get("SettingsPage_BindingAddFailed_Message"),
                    "settings.binding.add-failed");
                return;
            }

            NewBindingMatch = string.Empty;
            NewBindingPage = null;
            ReloadScriptPageBindingRows();
        }

        /// <summary>删除一条窗口绑定。</summary>
        public void RemoveScriptPageBinding(SettingsScriptPageBindingRow? row)
        {
            if (row is null || _settings is null)
            {
                return;
            }

            bool removed;
            try
            {
                removed = _settings.RemoveScriptPageBinding(row.Match);
            }
            catch
            {
                removed = false;
            }

            if (!removed)
            {
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_BindingRemoveFailed_Title"),
                    _localization.Get("SettingsPage_BindingRemoveFailed_Message"),
                    "settings.binding.remove-failed");
            }

            ReloadScriptPageBindingRows();
        }

        /// <summary>行内改绑：把某条匹配换到另一个话术页。</summary>
        private void TryReplaceScriptPageBinding(
            SettingsScriptPageBindingRow row,
            SettingsScriptPageOption page)
        {
            if (_settings is null)
            {
                row.RestoreSavedSelection();
                return;
            }

            bool replaced;
            try
            {
                replaced = _settings.ReplaceScriptPageBinding(row.Match, page.Id);
            }
            catch
            {
                replaced = false;
            }

            if (!replaced)
            {
                row.RestoreSavedSelection();
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_BindingReplaceFailed_Title"),
                    _localization.Get("SettingsPage_BindingRemoveFailed_Message"),
                    "settings.binding.replace-failed");
                return;
            }

            row.ApplyPage(page);
        }

        private void ReloadScriptPageBindingRows()
        {
            ScriptPageBindingRows.Clear();

            IReadOnlyList<WindowScriptBinding> bindings;
            try
            {
                bindings = _settings?.ScriptPageBindings ?? Array.Empty<WindowScriptBinding>();
            }
            catch
            {
                bindings = Array.Empty<WindowScriptBinding>();
            }

            foreach (var binding in bindings)
            {
                ScriptPageBindingRows.Add(new SettingsScriptPageBindingRow(
                    binding.Match,
                    binding.ScriptPageId,
                    ScriptPageOptions,
                    TryReplaceScriptPageBinding));
            }

            OnPropertyChanged(nameof(BindingEmptyVisibility));
            OnPropertyChanged(nameof(NoScriptPagesVisibility));
        }

        [ObservableProperty]
        private double _fontSize = ThemeCatalog.DefaultFontSize;

        [ObservableProperty]
        private SettingsWeightOption? _selectedWeight;

        [ObservableProperty]
        private bool _fontItalic;

        [ObservableProperty]
        private SettingsScopeOption? _selectedScope;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedSlotLayerText))]
        private ColorSlotEditor? _selectedSlot;

        [ObservableProperty]
        private Color _selectedSlotColor;

        [ObservableProperty]
        private string _customScopeKey = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DirtyVisibility))]
        private bool _isDirty;

        public bool IsImageSurface => SelectedSurface?.Kind == ThemeSurfaceKind.Image;

        public bool IsGradientSurface => SelectedSurface?.Kind == ThemeSurfaceKind.Gradient;

        public Visibility ImagePanelVisibility => IsImageSurface ? Visibility.Visible : Visibility.Collapsed;

        public Visibility GradientPanelVisibility => IsGradientSurface ? Visibility.Visible : Visibility.Collapsed;

        public Visibility DirtyVisibility => IsDirty ? Visibility.Visible : Visibility.Collapsed;

        public string WindowOpacityText => WindowOpacity.ToString("P0");

        /// <summary>窗口不透明度（整数百分比 0–100），供数字输入框双向绑定。</summary>
        public double WindowOpacityPercent
        {
            get => ToPercent(WindowOpacity);
            set
            {
                WindowOpacity = FromPercent(value);
                // 四舍五入后值不变时不会走 OnWindowOpacityChanged，这里主动回写整数显示。
                OnPropertyChanged();
            }
        }

        /// <summary>背景图不透明度（整数百分比 0–100），供数字输入框双向绑定。</summary>
        public double BackgroundImageOpacityPercent
        {
            get => ToPercent(BackgroundImageOpacity);
            set
            {
                BackgroundImageOpacity = FromPercent(value);
                OnPropertyChanged();
            }
        }

        private static double ToPercent(double ratio)
            => Math.Round(ratio * 100d, MidpointRounding.AwayFromZero);

        private static double FromPercent(double percent)
        {
            if (double.IsNaN(percent))
            {
                return 0d;
            }

            return Math.Clamp(Math.Round(percent, MidpointRounding.AwayFromZero), 0d, 100d) / 100d;
        }

        public string GradientAngleText => GradientAngle.ToString("0") + "°";

        public string SelectedSlotLayerText => SelectedSlot is null
            ? string.Empty
            : _localization.Format("SettingsPage_CurrentValueSource", SelectedSlot.LayerText);

        /// <summary>导出时建议的文件名。</summary>
        public string SuggestedExportName => string.IsNullOrWhiteSpace(ProfileName) ? "theme" : ProfileName.Trim();

        public SolidColorBrush GradientStartBrush => new(GradientStartColor);

        public SolidColorBrush GradientEndBrush => new(GradientEndColor);

        /// <summary>用当前皮肤导入一张背景图并切换到图片背景。</summary>
        public void SetBackgroundImage(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            {
                return;
            }

            var imported = _backgrounds.Import(sourcePath);

            _syncing = true;
            BackgroundImagePath = imported;
            SelectedSurface = SurfaceOptions.FirstOrDefault(s => s.Kind == ThemeSurfaceKind.Image);
            _syncing = false;

            MarkEdited();
        }

        /// <summary>首帧 TwoWay 绑定对初始值回写后清除脏标记（那不是用户编辑）。</summary>
        public void ResetDirtyState()
        {
            if (_syncing)
            {
                return;
            }

            IsDirty = false;
        }

        /// <summary>离开页面时丢弃未保存的预览，回到已保存皮肤。</summary>
        public void DiscardUnsavedPreview()
        {
            _previewTimer.Cancel();

            if (!IsDirty)
            {
                return;
            }

            var document = _theme.Document;
            var saved = document.Find(document.ActiveProfileId) ?? document.ActiveOrDefault();
            _theme.Preview(saved.Clone());
            IsDirty = false;
        }

        /// <summary>异步加载本机字体目录（服务内部只枚举一次并缓存）。</summary>
        public async System.Threading.Tasks.Task LoadFontCatalogAsync()
        {
            if (_fontsLoaded)
            {
                return;
            }

            try
            {
                var catalog = await _fontCatalog.GetFontsAsync();
                _allFonts = catalog.Families.Select(info => new FontFamilyOption(info)).ToList();
                if (catalog.IsFallback)
                {
                    Notify(
                        NoticeLevel.Warning,
                        _localization.Get("SettingsPage_FontLoading_Title"),
                        _localization.Format("SettingsPage_FontFallback_Message", _allFonts.Count),
                        "settings.font-catalog-fallback");
                }
            }
            catch (Exception ex)
            {
                // 异常原文只写诊断日志；面向用户显示通用提示。
                Debug.WriteLine($"[settings] 字体加载失败：{ex.GetType().Name}：{ex.Message}");
                _allFonts = ThemeCatalog.CommonFontFamilies
                    .Select(name => new FontFamilyOption(new FontFamilyInfo(name, name)))
                    .ToList();
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_FontLoading_Title"),
                    _localization.Get("SettingsPage_FontLoadFailed_Message"),
                    "settings.font-catalog-fallback");
            }

            _fontsLoaded = true;
            ApplyFontPresentation();
            RefreshFontSuggestions(string.Empty);
        }

        /// <summary>按输入过滤字体建议；空查询显示常用字体 + 少量按名排序的字体。</summary>
        public void RefreshFontSuggestions(string? query)
        {
            FontSuggestions.Clear();
            if (!_fontsLoaded)
            {
                return;
            }

            IEnumerable<FontFamilyOption> source;
            if (string.IsNullOrWhiteSpace(query))
            {
                var common = new List<FontFamilyOption>();

                // 最近使用（当前配置字体）置顶，其次常用字体。
                var current = FindFont(FontFamily);
                if (current is not null)
                {
                    common.Add(current);
                }

                foreach (var name in ThemeCatalog.CommonFontFamilies)
                {
                    var option = FindFont(name);
                    if (option is not null && !common.Contains(option))
                    {
                        common.Add(option);
                    }
                }

                var rest = _allFonts.Where(o => !common.Contains(o)).Take(40);
                source = common.Concat(rest);
            }
            else
            {
                source = _allFonts
                    .Where(o => o.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                o.FamilyName.Contains(query, StringComparison.OrdinalIgnoreCase))
                    .Take(60);
            }

            foreach (var option in source)
            {
                FontSuggestions.Add(option);
            }
        }

        /// <summary>选中一个字体项：显示名用于输入框，FamilyName 写入皮肤。</summary>
        public void ApplyFontOption(FontFamilyOption? option)
        {
            if (option is null)
            {
                return;
            }

            FontQuery = option.DisplayName;
            SelectedFontFamily = option.Family;
            IsFontUnavailable = false;
            FontFamily = option.FamilyName;
        }

        /// <summary>用户直接回车提交文本时，按显示名/家族名匹配；返回是否命中。</summary>
        public bool SubmitFontQuery(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var match = _allFonts.FirstOrDefault(o =>
                string.Equals(o.DisplayName, text, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(o.FamilyName, text, StringComparison.OrdinalIgnoreCase));

            match ??= _allFonts.FirstOrDefault(o =>
                o.DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                o.FamilyName.Contains(text, StringComparison.OrdinalIgnoreCase));

            if (match is null)
            {
                return false;
            }

            ApplyFontOption(match);
            return true;
        }

        private FontFamilyOption? FindFont(string familyName) => _allFonts.FirstOrDefault(o =>
            string.Equals(o.FamilyName, familyName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(o.DisplayName, familyName, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// 把配置中的字体映射到目录项；本机缺失时显示“不可用”，并回落到默认字体（不标脏）。
        /// </summary>
        private void ApplyFontPresentation()
        {
            if (!_fontsLoaded)
            {
                return;
            }

            var family = FontFamily;
            if (string.IsNullOrWhiteSpace(family))
            {
                FontQuery = _localization.Get("SettingsPage_DefaultFont");
                SelectedFontFamily = new FontFamily(ThemeCatalog.CommonFontFamilies[0]);
                IsFontUnavailable = false;
                return;
            }

            var option = FindFont(family);
            if (option is not null)
            {
                FontQuery = option.DisplayName;
                SelectedFontFamily = option.Family;
                IsFontUnavailable = false;
                return;
            }

            FontQuery = _localization.Format("SettingsPage_FontUnavailableSuffix", family);
            SelectedFontFamily = new FontFamily(ThemeCatalog.CommonFontFamilies[0]);
            IsFontUnavailable = true;

            _syncing = true;
            FontFamily = string.Empty;
            _syncing = false;

            _profile.Global.Font ??= new ThemeFontSpec();
            _profile.Global.Font.Family = null;
            _theme.Preview(_profile.Clone());
        }

        /// <summary>从持久化文档重新加载编辑状态。</summary>
        public void LoadFromSaved()
        {
            _previewTimer.Cancel();
            _syncing = true;

            var document = _theme.Document;
            var saved = document.Find(document.ActiveProfileId) ?? document.ActiveOrDefault();
            _profile = saved.Clone();
            ThemeCatalog.EnsureScopes(_profile);

            Profiles.Clear();
            foreach (var profile in document.Profiles)
            {
                Profiles.Add(CreateProfileOption(profile));
            }
            if (Profiles.All(p => !string.Equals(p.Profile.Id, _profile.Id, StringComparison.OrdinalIgnoreCase)))
            {
                Profiles.Add(CreateProfileOption(_profile));
            }
            SelectedProfile = Profiles.FirstOrDefault(
                p => string.Equals(p.Profile.Id, _profile.Id, StringComparison.OrdinalIgnoreCase));

            ProfileName = _profile.Name;
            SelectedSurface = SurfaceOptions.FirstOrDefault(
                s => s.Kind == (_profile.Window.Surface ?? ThemeSurfaceKind.Acrylic));
            WindowOpacity = _profile.Window.Opacity ?? 1d;
            CornerRadius = _profile.Global.CornerRadius ?? 8d;
            BackgroundImagePath = _profile.Window.BackgroundImagePath ?? string.Empty;
            BackgroundImageOpacity = _profile.Window.BackgroundImageOpacity ?? 1d;

            var gradient = _profile.Window.Gradient;
            GradientStartColor = ParseColor(
                gradient?.Stops.ElementAtOrDefault(0)?.Color ??
                _profile.Global.GetColor(ThemeColorSlot.Background));
            GradientEndColor = ParseColor(
                gradient?.Stops.ElementAtOrDefault(1)?.Color ??
                _profile.Global.GetColor(ThemeColorSlot.Foreground));
            GradientAngle = gradient?.Angle ?? 90d;

            var font = _profile.Global.Font ??= new ThemeFontSpec();
            FontFamily = font.Family ?? string.Empty;
            FontSize = font.Size ?? ThemeCatalog.DefaultFontSize;
            SelectedWeight = WeightOptions.FirstOrDefault(w => w.Value == (font.Weight ?? DefaultWeight)) ??
                WeightOptions.ElementAtOrDefault(3);
            FontItalic = font.Italic ?? false;

            SelectedScope ??= Scopes.FirstOrDefault();
            IsDirty = false;

            _syncing = false;

            RebuildSlots();
            RebuildPalette();

            OnPropertyChanged(nameof(GradientStartBrush));
            OnPropertyChanged(nameof(GradientEndBrush));

            _theme.Preview(_profile.Clone());

            if (_fontsLoaded)
            {
                ApplyFontPresentation();
            }
        }

        private void MarkEdited()
        {
            if (_syncing || !_initialized)
            {
                return;
            }

            IsDirty = true;
            PushPreview();
        }

        private static readonly bool PreviewDisabledForDiag = string.Equals(
            Environment.GetEnvironmentVariable("JUNECHO_DIAG_NO_PREVIEW"), "1", StringComparison.Ordinal);

        private void PushPreview()
        {
            if (_syncing)
            {
                return;
            }

            SyncProfileFromFields();

            // 实验开关：只更新工作副本、不下发主题，用于隔离“Preview→ThemeChanged”链路。
            if (PreviewDisabledForDiag)
            {
                return;
            }

            // 拖动滑块等高频编辑会连续触发主题变更，统一在 Preview 调用处节流。
            _previewTimer.Reset();
        }

        private void ApplyPreview()
        {
            if (_dispatcher is null)
            {
                // 保留原语义：拿不到 UI 队列时直接在当前线程执行，不丢弃预览。
                _theme.Preview(_profile.Clone());
                return;
            }

            UiThread.TryInvoke(_dispatcher, () => _theme.Preview(_profile.Clone()));
        }

        /// <summary>把界面字段写回工作副本（颜色槽位由 ColorSlotEditor 直接改工作副本）。</summary>
        private void SyncProfileFromFields()
        {
            if (!string.IsNullOrWhiteSpace(ProfileName))
            {
                _profile.Name = ProfileName.Trim();
            }

            _profile.Window.Surface = SelectedSurface?.Kind ?? ThemeSurfaceKind.Acrylic;
            _profile.Window.Opacity = WindowOpacity;
            if (!double.IsNaN(CornerRadius))
            {
                _profile.Global.CornerRadius = Math.Clamp(CornerRadius, 0d, 24d);
            }
            _profile.Window.BackgroundImagePath = string.IsNullOrWhiteSpace(BackgroundImagePath)
                ? null
                : BackgroundImagePath;
            _profile.Window.BackgroundImageOpacity = BackgroundImageOpacity;

            var gradient = _profile.Window.Gradient ??= new ThemeGradient();
            gradient.Angle = GradientAngle;
            gradient.Stops.Clear();
            gradient.Stops.Add(new ThemeGradientStop { Color = ThemeBrushes.ToHex(GradientStartColor), Offset = 0d });
            gradient.Stops.Add(new ThemeGradientStop { Color = ThemeBrushes.ToHex(GradientEndColor), Offset = 1d });

            var font = _profile.Global.Font ??= new ThemeFontSpec();
            font.Family = string.IsNullOrWhiteSpace(FontFamily) ? null : FontFamily.Trim();
            if (!double.IsNaN(FontSize))
            {
                font.Size = FontSize;
            }
            font.Weight = SelectedWeight?.Value;
            font.Italic = FontItalic;
        }

        private void RebuildSlots()
        {
            if (SelectedScope is null)
            {
                return;
            }

            _syncing = true;
            Slots.Clear();

            var owner = GetScopeStyle(_profile, SelectedScope);
            var resolved = ResolveScope(_profile, SelectedScope);

            foreach (var slot in ThemeCatalog.AllSlots)
            {
                var overrideHex = owner.GetColor(slot);
                var resolvedColor = resolved.ResolveColor(slot);

                Slots.Add(new ColorSlotEditor(
                    slot,
                    GetColorSlotName(slot),
                    owner,
                    overrideHex ?? resolvedColor?.Value,
                    overrideHex is not null,
                    resolvedColor is null ? _localization.Get("SettingsPage_Unset") : GetLayerText(resolvedColor.Value.Layer),
                    OnSlotEdited));
            }

            SelectedSlot = Slots.FirstOrDefault();
            _syncing = false;
        }

        /// <summary>公共配色的六个语义项（顺序即界面顺序）。</summary>
        private static readonly ThemeColorSlot[] PaletteSlots =
        {
            ThemeColorSlot.Background,
            ThemeColorSlot.Foreground,
            ThemeColorSlot.Border,
            ThemeColorSlot.SelectedBackground,
            ThemeColorSlot.HoverBackground,
            ThemeColorSlot.Accent
        };

        private void RebuildPalette()
        {
            _syncing = true;
            Palette.Clear();

            var resolved = ThemeResolver.Resolve(_profile);
            foreach (var slot in PaletteSlots)
            {
                var hex = _profile.Global.GetColor(slot) ?? resolved.ResolveColor(slot)?.Value;
                Palette.Add(new PublicColorEditor(slot, GetColorSlotName(slot), hex, _profile, OnPaletteEdited));
            }

            UpdatePresetSelection();

            _syncing = false;
        }

        /// <summary>
        /// 整套应用预置方案：写入当前皮肤全局层（背景同时同步窗口层），
        /// 不切换皮肤，未保存前仍可撤销。
        /// </summary>
        public void ApplyPalettePreset(PalettePresetOption? option)
        {
            if (option is null)
            {
                return;
            }

            foreach (var pair in option.Preset.Colors)
            {
                _profile.Global.SetColor(pair.Key, pair.Value);
                if (pair.Key == ThemeColorSlot.Background)
                {
                    _profile.Window.SetColor(ThemeColorSlot.Background, pair.Value);
                }
            }

            RebuildPalette();
            IsDirty = true;
            PushPreview();
        }

        /// <summary>当前皮肤六个语义色与某方案完全一致时标记为“当前方案”，否则都不选中。</summary>
        private void UpdatePresetSelection()
        {
            var resolved = ThemeResolver.Resolve(_profile);
            foreach (var option in PalettePresets)
            {
                option.IsSelected = option.Preset.Colors.All(pair =>
                    string.Equals(
                        resolved.ResolveColor(pair.Key)?.Value,
                        pair.Value,
                        StringComparison.OrdinalIgnoreCase));
            }
        }

        private void OnPaletteEdited()
        {
            if (_syncing)
            {
                return;
            }

            IsDirty = true;
            UpdatePresetSelection();
            PushPreview();
        }

        private static ThemeStyleOverride GetScopeStyle(ThemeProfile profile, SettingsScopeOption scope)
        {
            if (string.Equals(scope.Key, ThemeKeys.Global, StringComparison.OrdinalIgnoreCase))
            {
                return profile.Global;
            }
            if (string.Equals(scope.Key, ThemeKeys.Window, StringComparison.OrdinalIgnoreCase))
            {
                return profile.Window;
            }

            return scope.IsRegion
                ? profile.EnsureRegion(scope.Key, scope.DisplayName).Style
                : profile.EnsureControl(scope.Key, scope.DisplayName).Style;
        }

        private static ResolvedThemeStyle ResolveScope(ThemeProfile profile, SettingsScopeOption scope)
        {
            if (string.Equals(scope.Key, ThemeKeys.Global, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(scope.Key, ThemeKeys.Window, StringComparison.OrdinalIgnoreCase))
            {
                return ThemeResolver.Resolve(profile);
            }

            return scope.IsRegion
                ? ThemeResolver.Resolve(profile, scope.Key)
                : ThemeResolver.Resolve(profile, scope.Key, scope.Key);
        }

        private static readonly IReadOnlyDictionary<string, string> ScopeResourceKeys =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [ThemeKeys.RegionNavigation] = "ThemeRegion_Navigation",
                [ThemeKeys.RegionContent] = "ThemeRegion_Content",
                [ThemeKeys.RegionTitleBar] = "ThemeRegion_TitleBar",
                [ThemeKeys.ControlType("Button")] = "ThemeControl_Button",
                [ThemeKeys.ControlType("TextBox")] = "ThemeControl_TextBox",
                [ThemeKeys.ControlType("ToggleSwitch")] = "ThemeControl_ToggleSwitch",
                [ThemeKeys.ControlType("Slider")] = "ThemeControl_Slider",
                [ThemeKeys.ControlType("ComboBox")] = "ThemeControl_ComboBox",
                [ThemeKeys.ControlType("CheckBox")] = "ThemeControl_CheckBox",
                [ThemeKeys.ControlType("RadioButton")] = "ThemeControl_RadioButton",
                [ThemeKeys.ControlType("NavigationView")] = "ThemeControl_NavigationView",
                [ThemeKeys.ControlType("NavigationViewItem")] = "ThemeControl_NavigationViewItem",
                [ThemeKeys.ControlType("ListViewItem")] = "ThemeControl_ListViewItem",
                [ThemeKeys.ControlType("TreeViewItem")] = "ThemeControl_TreeViewItem",
                [ThemeKeys.ControlType("Expander")] = "ThemeControl_Expander",
                [ThemeKeys.ControlType("Info" + "Bar")] = "ThemeControl_InfoPanel",
                [ThemeKeys.ControlType("TextBlock")] = "ThemeControl_TextBlock"
            };

        private static readonly IReadOnlyDictionary<string, string> PaletteResourceKeys =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["dark-default"] = "ThemePalette_DarkDefault",
                ["light"] = "ThemePalette_Light",
                ["low-saturation"] = "ThemePalette_LowSaturation",
                ["high-contrast"] = "ThemePalette_HighContrast",
                ["eye-care"] = "ThemePalette_EyeCare"
            };

        private SettingsProfileOption CreateProfileOption(ThemeProfile profile)
            => new(profile.Clone(), GetProfileDisplayName(profile));

        private string GetProfileDisplayName(ThemeProfile profile)
        {
            var resourceKey = profile.Id?.ToLowerInvariant() switch
            {
                "dark" => "ThemeProfile_Dark",
                "light" => "ThemeProfile_Light",
                "glass" => "ThemeProfile_Glass",
                "wallpaper" => "ThemeProfile_Wallpaper",
                _ => null
            };

            // 用户改过名后保留用户输入；只有仍是内置默认名时才做 UI 层本地化。
            return resourceKey is not null && IsDefaultProfileName(profile)
                ? _localization.Get(resourceKey)
                : profile.Name;
        }

        private static bool IsDefaultProfileName(ThemeProfile profile)
            => (profile.Id?.ToLowerInvariant(), profile.Name) switch
            {
                ("dark", "深色") or ("dark", "Dark") => true,
                ("light", "浅色") or ("light", "Light") => true,
                ("glass", "透明玻璃") or ("glass", "Transparent glass") => true,
                ("wallpaper", "自定义背景") or ("wallpaper", "Custom background") => true,
                _ => false
            };

        private string GetScopeDisplayName(ThemeCatalog.ScopeDescriptor scope)
            => ScopeResourceKeys.TryGetValue(scope.Key, out var resourceKey)
                ? _localization.Get(resourceKey)
                : scope.DisplayName;

        private string GetPaletteName(ThemePalettePreset preset)
            => PaletteResourceKeys.TryGetValue(preset.Id, out var resourceKey)
                ? _localization.Get(resourceKey)
                : preset.Name;

        private string GetColorSlotName(ThemeColorSlot slot) => slot switch
        {
            ThemeColorSlot.Background => _localization.Get("ThemeColor_Background"),
            ThemeColorSlot.Foreground => _localization.Get("ThemeColor_Foreground"),
            ThemeColorSlot.Border => _localization.Get("ThemeColor_Border"),
            ThemeColorSlot.Accent => _localization.Get("ThemeColor_Accent"),
            ThemeColorSlot.HoverBackground => _localization.Get("ThemeColor_HoverBackground"),
            ThemeColorSlot.PressedBackground => _localization.Get("ThemeColor_PressedBackground"),
            ThemeColorSlot.SelectedBackground => _localization.Get("ThemeColor_SelectedBackground"),
            ThemeColorSlot.SelectedForeground => _localization.Get("ThemeColor_SelectedForeground"),
            ThemeColorSlot.DisabledForeground => _localization.Get("ThemeColor_DisabledForeground"),
            ThemeColorSlot.PlaceholderForeground => _localization.Get("ThemeColor_PlaceholderForeground"),
            ThemeColorSlot.Icon => _localization.Get("ThemeColor_Icon"),
            _ => slot.ToString()
        };

        private string GetLayerText(ThemeLayer layer) => layer switch
        {
            ThemeLayer.Global => _localization.Get("ThemeLayer_Global"),
            ThemeLayer.Window => _localization.Get("ThemeLayer_Window"),
            ThemeLayer.Region => _localization.Get("ThemeLayer_Region"),
            ThemeLayer.Control => _localization.Get("ThemeLayer_Control"),
            _ => layer.ToString()
        };

        private string GetSurfaceName(ThemeSurfaceKind kind) => kind switch
        {
            ThemeSurfaceKind.SolidColor => _localization.Get("ThemeSurface_SolidColor"),
            ThemeSurfaceKind.Image => _localization.Get("ThemeSurface_Image"),
            ThemeSurfaceKind.Gradient => _localization.Get("ThemeSurface_Gradient"),
            ThemeSurfaceKind.Acrylic => _localization.Get("ThemeSurface_Acrylic"),
            ThemeSurfaceKind.Transparent => _localization.Get("ThemeSurface_Transparent"),
            ThemeSurfaceKind.Mica => _localization.Get("ThemeSurface_Mica"),
            _ => kind.ToString()
        };

        private static Color ParseColor(string? hex) => ThemeBrushes.ToColor(hex) ?? Microsoft.UI.Colors.Transparent;

        private static string CreateProfileId() => "custom-" + Guid.NewGuid().ToString("N")[..8];

        private void OnSlotEdited()
        {
            if (_syncing)
            {
                return;
            }

            IsDirty = true;
            PushPreview();
            OnPropertyChanged(nameof(SelectedSlotLayerText));
        }

        partial void OnProfileNameChanged(string value) => MarkEdited();

        partial void OnSelectedSurfaceChanged(SettingsSurfaceOption? value) => MarkEdited();

        partial void OnWindowOpacityChanged(double value) => MarkEdited();

        partial void OnCornerRadiusChanged(double value) => MarkEdited();

        partial void OnAdsorptionEnabledChanged(bool value)
        {
            if (_syncing || _settings is null)
            {
                return;
            }

            try
            {
                // setter 内部会立即落盘并触发 Changed，这里只写属性。
                _settings.AdsorptionEnabled = value;
            }
            catch
            {
                // 持久化失败不影响开关本身。
            }
        }

        partial void OnSelectedLanguageChanged(LanguageChoice? value)
        {
            if (_languageSyncing || value is null)
            {
                return;
            }

            try
            {
                // 语言立即落盘；本阶段不做热切换，提示用户重启。
                if (_settings?.SetLanguage(value.Value) == true)
                {
                    LanguageRestartHintVisibility = Visibility.Visible;
                }
            }
            catch
            {
                // 持久化失败不影响下拉框显示。
            }
        }

        partial void OnScriptRandomSendFromParentChanged(bool value)
        {
            if (_syncing)
            {
                return;
            }

            try
            {
                // 未变化或写入失败时 setter 返回 false；此时保持用户当前看到的开关状态，不回写。
                _settings?.SetScriptRandomSendFromParent(value);
            }
            catch
            {
                // 持久化失败不影响开关显示。
            }
        }

        partial void OnSuperInputEnabledChanged(bool value)
        {
            OnPropertyChanged(nameof(SuperInputHeaderOpacity));

            if (_syncing)
            {
                return;
            }

            // 关闭总开关时强制收起，收起状态下不能展开。
            if (!value)
            {
                SuperInputExpanded = false;
            }

            try
            {
                _settings?.SetSuperInput(enabled: value);
            }
            catch
            {
                // 持久化失败不影响开关本身。
            }
        }

        partial void OnSuperInputExpandedChanged(bool value)
        {
            if (value && !SuperInputEnabled)
            {
                // 总开关关闭时不允许展开，立即回弹为收起。
                SuperInputExpanded = false;
            }
        }

        partial void OnSuperInputBottomOffsetChanged(double value)
        {
            if (_syncing)
            {
                return;
            }

            try
            {
                _settings?.SetSuperInput(bottomOffset: (int)Math.Round(value));
            }
            catch
            {
                // 持久化失败不影响输入框本身。
            }
        }

        partial void OnSuperInputMaxCandidatesChanged(double value)
        {
            if (_syncing)
            {
                return;
            }

            try
            {
                _settings?.SetSuperInput(maxCandidates: (int)Math.Round(value));
            }
            catch
            {
                // 持久化失败不影响输入框本身。
            }
        }

        partial void OnSuperInputAutoSendChanged(bool value)
        {
            if (_syncing)
            {
                return;
            }

            try
            {
                _settings?.SetSuperInputAutoSend(value);
            }
            catch
            {
                // 持久化失败不影响开关本身。
            }
        }

        partial void OnBackgroundImageOpacityChanged(double value) => MarkEdited();

        partial void OnGradientStartColorChanged(Color value) => MarkEdited();

        partial void OnGradientEndColorChanged(Color value) => MarkEdited();

        partial void OnGradientAngleChanged(double value) => MarkEdited();

        partial void OnFontFamilyChanged(string value) => MarkEdited();

        partial void OnFontSizeChanged(double value) => MarkEdited();

        partial void OnSelectedWeightChanged(SettingsWeightOption? value) => MarkEdited();

        partial void OnFontItalicChanged(bool value) => MarkEdited();

        partial void OnSelectedProfileChanged(SettingsProfileOption? value)
        {
            var selected = value?.Profile;
            if (_syncing || selected is null)
            {
                return;
            }

            if (string.Equals(selected.Id, _profile.Id, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (IsDirty)
            {
                // 不静默丢弃：回退下拉选择，并提示先保存或撤销。
                _syncing = true;
                SelectedProfile = Profiles.FirstOrDefault(
                    p => string.Equals(p.Profile.Id, _profile.Id, StringComparison.OrdinalIgnoreCase));
                _syncing = false;
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_SwitchBlocked_Title"),
                    _localization.Get("SettingsPage_SwitchBlocked_Message"),
                    "settings.switch-blocked");
                return;
            }

            _theme.SelectProfile(selected.Id);
            LoadFromSaved();
        }

        partial void OnSelectedScopeChanged(SettingsScopeOption? value)
        {
            if (_syncing)
            {
                return;
            }

            RebuildSlots();
        }

        partial void OnSelectedSlotChanged(ColorSlotEditor? value)
        {
            _syncing = true;
            SelectedSlotColor = value?.Color ?? Microsoft.UI.Colors.Transparent;
            _syncing = false;
        }

        partial void OnSelectedSlotColorChanged(Color value)
        {
            if (_syncing || SelectedSlot is null)
            {
                return;
            }

            SelectedSlot.Color = value;
        }

        [RelayCommand]
        private void Commit()
        {
            _previewTimer.Cancel();
            SyncProfileFromFields();
            if (string.IsNullOrWhiteSpace(_profile.Name))
            {
                _profile.Name = _localization.Get("SettingsPage_CustomSkinName");
            }

            _theme.Commit(_profile);
            Notify(
                NoticeLevel.Success,
                _localization.Get("SettingsPage_Saved_Title"),
                _localization.Format("SettingsPage_Saved_Message", _profile.Name),
                "settings.commit");
            LoadFromSaved();
        }

        [RelayCommand]
        private void Revert()
        {
            LoadFromSaved();
            Notify(
                NoticeLevel.Info,
                _localization.Get("SettingsPage_Reverted_Title"),
                _localization.Get("SettingsPage_Reverted_Message"),
                "settings.revert");
        }

        [RelayCommand]
        private void NewProfile()
        {
            var profile = ThemeCatalog.CreateBlankProfile(
                CreateProfileId(),
                _localization.Get("SettingsPage_CustomSkinName"));
            profile.Variant = _theme.ActiveProfile.Variant;
            _theme.Commit(profile);
            LoadFromSaved();
            Notify(
                NoticeLevel.Success,
                _localization.Get("SettingsPage_Created_Title"),
                _localization.Get("SettingsPage_Created_Message"),
                "settings.profile-create");
        }

        [RelayCommand]
        private void DuplicateProfile()
        {
            var clone = _profile.Clone();
            clone.Id = CreateProfileId();
            clone.Name = _localization.Format("SettingsPage_CopySuffix", _profile.Name);
            _theme.Commit(clone);
            LoadFromSaved();
            Notify(
                NoticeLevel.Success,
                _localization.Get("SettingsPage_Copied_Title"),
                _localization.Format("SettingsPage_Copied_Message", _profile.Name),
                "settings.profile-clone");
        }

        /// <summary>恢复内置默认皮肤（由页面确认后调用）。</summary>
        public void RestoreDefaults()
        {
            _theme.RestoreDefaults();
            LoadFromSaved();
            Notify(
                NoticeLevel.Success,
                _localization.Get("SettingsPage_Restored_Title"),
                _localization.Get("SettingsPage_Restored_Message"),
                "settings.restore-defaults");
        }

        [RelayCommand]
        private void DeleteProfile()
        {
            if (_theme.Document.Profiles.Count <= 1)
            {
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_CannotDelete_Title"),
                    _localization.Get("SettingsPage_CannotDelete_Message"),
                    "settings.profile-keep-one");
                return;
            }

            var name = _profile.Name;
            if (!_theme.DeleteProfile(_profile.Id))
            {
                Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_DeleteFailed_Title"),
                    _localization.Format("SettingsPage_DeleteFailed_Message", name),
                    "settings.profile-delete-failed");
                return;
            }

            LoadFromSaved();
            Notify(
                NoticeLevel.Success,
                _localization.Get("SettingsPage_Deleted_Title"),
                _localization.Format("SettingsPage_Deleted_Message", name),
                "settings.profile-delete");
        }

        /// <summary>导出当前皮肤（已保存版本）到指定路径。</summary>
        public void ExportProfile(string targetFilePath)
        {
            LastExportPath = _theme.ExportProfile(_profile.Id, targetFilePath);
            Notify(
                NoticeLevel.Success,
                _localization.Get("SettingsPage_Exported_Title"),
                _localization.Get("SettingsPage_Exported_Message"),
                "settings.export");
        }

        /// <summary>从皮肤文件导入并应用。</summary>
        public void ImportProfile(string sourceFilePath)
        {
            var imported = _theme.ImportProfile(sourceFilePath);
            LoadFromSaved();
            Notify(
                NoticeLevel.Success,
                _localization.Get("SettingsPage_Imported_Title"),
                _localization.Format("SettingsPage_Imported_Message", imported.Name),
                "settings.import");
        }

        [RelayCommand]
        private void ClearSlotOverride()
        {
            if (SelectedSlot is null)
            {
                return;
            }

            SelectedSlot.IsOverridden = false;
        }

        [RelayCommand]
        private void AddCustomScope()
        {
            var key = CustomScopeKey?.Trim() ?? string.Empty;
            if (!key.StartsWith(CustomScopePrefix, StringComparison.OrdinalIgnoreCase))
            {
                Notify(
                    NoticeLevel.Warning,
                    _localization.Get("SettingsPage_InvalidScopeKey_Title"),
                    _localization.Get("SettingsPage_InvalidScopeKey_Message"),
                    "settings.scope-key-invalid");
                return;
            }

            key = key.ToLowerInvariant();
            var scope = Scopes.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
            if (scope is null)
            {
                scope = new SettingsScopeOption(
                    key,
                    _localization.Format("SettingsPage_ScopeControl", key),
                    false);
                Scopes.Add(scope);
            }

            _profile.EnsureControl(key, key);
            CustomScopeKey = string.Empty;

            _syncing = true;
            SelectedScope = scope;
            _syncing = false;

            RebuildSlots();
            IsDirty = true;
            PushPreview();
        }
    }
}
