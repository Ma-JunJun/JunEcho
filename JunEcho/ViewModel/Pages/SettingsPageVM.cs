using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;

using CommonModel.Theming;
using CommonModel.Utility;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using JunEcho.Model.Entities;
using JunEcho.Theming;

using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using Windows.UI;

namespace JunEcho.ViewModel.Pages
{
    /// <summary>窗口背景格式选项。</summary>
    public sealed record SettingsSurfaceOption(ThemeSurfaceKind Kind, string Name);

    /// <summary>字重选项。</summary>
    public sealed record SettingsWeightOption(int Value, string Name);

    /// <summary>设置页中可编辑的作用域（全局/窗口/区域/控件）。</summary>
    public sealed record SettingsScopeOption(string Key, string DisplayName, bool IsRegion);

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
    /// 设置页 ViewModel：皮肤管理、窗口背景、控件级颜色、字体与实时预览。
    /// 只通过 IThemeService / ThemeResolver / ThemeCatalog 与主题引擎对接。
    /// </summary>
    public sealed partial class SettingsPageVM : ObservableObject
    {
        private const string CustomScopePrefix = "control.";
        private const int DefaultWeight = 400;

        private readonly IThemeService _theme;
        private readonly IThemeBackgroundLibrary _backgrounds;
        private readonly DispatcherQueue? _dispatcher;
        private readonly DebounceTimer _previewTimer;

        private ThemeProfile _profile = ThemeCatalog.CreateDefaultProfile();
        private bool _syncing;
        private bool _initialized;

        public SettingsPageVM(IThemeService theme, IThemeBackgroundLibrary backgrounds)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _backgrounds = backgrounds ?? throw new ArgumentNullException(nameof(backgrounds));
            _dispatcher = DispatcherQueue.GetForCurrentThread();
            _previewTimer = new DebounceTimer(80, ApplyPreview);

            foreach (var kind in Enum.GetValues<ThemeSurfaceKind>())
            {
                SurfaceOptions.Add(new SettingsSurfaceOption(kind, GetSurfaceName(kind)));
            }

            for (var weight = 100; weight <= 900; weight += 100)
            {
                WeightOptions.Add(new SettingsWeightOption(weight, ThemeJson.WeightToText(weight)));
            }

            Scopes.Add(new SettingsScopeOption(ThemeKeys.Global, "全局（所有控件）", true));
            Scopes.Add(new SettingsScopeOption(ThemeKeys.Window, "窗口（整窗）", true));
            foreach (var region in ThemeCatalog.DefaultRegions)
            {
                Scopes.Add(new SettingsScopeOption(region.Key, "区域 / " + region.DisplayName, true));
            }
            foreach (var control in ThemeCatalog.DefaultControls)
            {
                Scopes.Add(new SettingsScopeOption(control.Key, "控件 / " + control.DisplayName, false));
            }

            LoadFromSaved();
            _initialized = true;
        }

        /// <summary>皮肤列表（副本，避免直接改动文档对象）。</summary>
        public ObservableCollection<ThemeProfile> Profiles { get; } = new();

        /// <summary>窗口背景格式选项。</summary>
        public ObservableCollection<SettingsSurfaceOption> SurfaceOptions { get; } = new();

        /// <summary>字重选项。</summary>
        public ObservableCollection<SettingsWeightOption> WeightOptions { get; } = new();

        /// <summary>可编辑作用域。</summary>
        public ObservableCollection<SettingsScopeOption> Scopes { get; } = new();

        /// <summary>当前作用域的颜色槽位。</summary>
        public ObservableCollection<ColorSlotEditor> Slots { get; } = new();

        /// <summary>页面消息。</summary>
        public ResultMessage MessageInfo { get; } = new();

        /// <summary>常用字体族。</summary>
        public IReadOnlyList<string> FontFamilies => ThemeCatalog.CommonFontFamilies;

        [ObservableProperty]
        private ThemeProfile? _selectedProfile;

        [ObservableProperty]
        private string _profileName = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsImageSurface))]
        [NotifyPropertyChangedFor(nameof(IsGradientSurface))]
        [NotifyPropertyChangedFor(nameof(ImagePanelVisibility))]
        [NotifyPropertyChangedFor(nameof(GradientPanelVisibility))]
        private SettingsSurfaceOption? _selectedSurface;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(WindowColorBrush))]
        private Color _windowColor;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(WindowOpacityText))]
        [NotifyPropertyChangedFor(nameof(WindowOpacityPercent))]
        private double _windowOpacity = 1d;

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
            : "当前值来源：" + SelectedSlot.LayerText;

        /// <summary>导出时建议的文件名。</summary>
        public string SuggestedExportName => string.IsNullOrWhiteSpace(ProfileName) ? "theme" : ProfileName.Trim();

        public SolidColorBrush WindowColorBrush => new(WindowColor);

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
                Profiles.Add(profile.Clone());
            }
            if (Profiles.All(p => !string.Equals(p.Id, _profile.Id, StringComparison.OrdinalIgnoreCase)))
            {
                Profiles.Add(_profile.Clone());
            }
            SelectedProfile = Profiles.FirstOrDefault(
                p => string.Equals(p.Id, _profile.Id, StringComparison.OrdinalIgnoreCase));

            ProfileName = _profile.Name;
            SelectedSurface = SurfaceOptions.FirstOrDefault(
                s => s.Kind == (_profile.Window.Surface ?? ThemeSurfaceKind.Acrylic));
            WindowColor = ParseColor(
                _profile.Window.GetColor(ThemeColorSlot.Background) ??
                _profile.Global.GetColor(ThemeColorSlot.Background));
            WindowOpacity = _profile.Window.Opacity ?? 1d;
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

            OnPropertyChanged(nameof(WindowColorBrush));
            OnPropertyChanged(nameof(GradientStartBrush));
            OnPropertyChanged(nameof(GradientEndBrush));

            _theme.Preview(_profile.Clone());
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
            if (_dispatcher is null || _dispatcher.HasThreadAccess)
            {
                _theme.Preview(_profile.Clone());
                return;
            }

            _dispatcher.TryEnqueue(() => _theme.Preview(_profile.Clone()));
        }

        /// <summary>把界面字段写回工作副本（颜色槽位由 ColorSlotEditor 直接改工作副本）。</summary>
        private void SyncProfileFromFields()
        {
            if (!string.IsNullOrWhiteSpace(ProfileName))
            {
                _profile.Name = ProfileName.Trim();
            }

            _profile.Window.Surface = SelectedSurface?.Kind ?? ThemeSurfaceKind.Acrylic;
            _profile.Window.SetColor(ThemeColorSlot.Background, ThemeBrushes.ToHex(WindowColor));
            _profile.Window.Opacity = WindowOpacity;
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
                    ThemeCatalog.GetSlotDisplayName(slot),
                    owner,
                    overrideHex ?? resolvedColor?.Value,
                    overrideHex is not null,
                    resolvedColor is null ? "未设置" : GetLayerText(resolvedColor.Value.Layer),
                    OnSlotEdited));
            }

            SelectedSlot = Slots.FirstOrDefault();
            _syncing = false;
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

        private static string GetLayerText(ThemeLayer layer) => layer switch
        {
            ThemeLayer.Global => "全局层",
            ThemeLayer.Window => "窗口层",
            ThemeLayer.Region => "区域/页面层",
            ThemeLayer.Control => "控件层",
            _ => layer.ToString()
        };

        private static string GetSurfaceName(ThemeSurfaceKind kind) => kind switch
        {
            ThemeSurfaceKind.SolidColor => "纯色",
            ThemeSurfaceKind.Image => "图片",
            ThemeSurfaceKind.Gradient => "渐变",
            ThemeSurfaceKind.Acrylic => "亚克力",
            ThemeSurfaceKind.Transparent => "透明",
            ThemeSurfaceKind.Mica => "云母",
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

        partial void OnWindowColorChanged(Color value) => MarkEdited();

        partial void OnWindowOpacityChanged(double value) => MarkEdited();

        partial void OnBackgroundImageOpacityChanged(double value) => MarkEdited();

        partial void OnGradientStartColorChanged(Color value) => MarkEdited();

        partial void OnGradientEndColorChanged(Color value) => MarkEdited();

        partial void OnGradientAngleChanged(double value) => MarkEdited();

        partial void OnFontFamilyChanged(string value) => MarkEdited();

        partial void OnFontSizeChanged(double value) => MarkEdited();

        partial void OnSelectedWeightChanged(SettingsWeightOption? value) => MarkEdited();

        partial void OnFontItalicChanged(bool value) => MarkEdited();

        partial void OnSelectedProfileChanged(ThemeProfile? value)
        {
            if (_syncing || value is null)
            {
                return;
            }

            if (string.Equals(value.Id, _profile.Id, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _theme.SelectProfile(value.Id);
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
                _profile.Name = "自定义皮肤";
            }

            _theme.Commit(_profile);
            MessageInfo.ShowMessage("已保存", $"皮肤「{_profile.Name}」已应用并写入配置。");
            LoadFromSaved();
        }

        [RelayCommand]
        private void Revert()
        {
            LoadFromSaved();
            MessageInfo.ShowMessage("已撤销", "未保存的修改已还原为已保存皮肤。");
        }

        [RelayCommand]
        private void NewProfile()
        {
            var profile = ThemeCatalog.CreateBlankProfile(CreateProfileId(), "自定义皮肤");
            profile.Variant = _theme.ActiveProfile.Variant;
            _theme.Commit(profile);
            LoadFromSaved();
            MessageInfo.ShowMessage("已创建", "已新建空白皮肤，可直接编辑并保存。");
        }

        [RelayCommand]
        private void DuplicateProfile()
        {
            var clone = _profile.Clone();
            clone.Id = CreateProfileId();
            clone.Name = _profile.Name + " 副本";
            _theme.Commit(clone);
            LoadFromSaved();
            MessageInfo.ShowMessage("已复制", $"已基于「{_profile.Name}」创建副本。");
        }

        /// <summary>恢复内置默认皮肤（由页面确认后调用）。</summary>
        public void RestoreDefaults()
        {
            _theme.RestoreDefaults();
            LoadFromSaved();
            MessageInfo.ShowMessage("已恢复默认", "已恢复内置皮肤。");
        }

        [RelayCommand]
        private void DeleteProfile()
        {
            if (_theme.Document.Profiles.Count <= 1)
            {
                MessageInfo.ShowMessage("无法删除", "至少需要保留一套皮肤。", InfoBarSeverity.Warning);
                return;
            }

            var name = _profile.Name;
            if (!_theme.DeleteProfile(_profile.Id))
            {
                MessageInfo.ShowMessage("删除失败", $"皮肤「{name}」不存在或已被删除。", InfoBarSeverity.Error);
                return;
            }

            LoadFromSaved();
            MessageInfo.ShowMessage("已删除", $"皮肤「{name}」已删除。");
        }

        /// <summary>导出当前皮肤（已保存版本）到指定路径。</summary>
        public void ExportProfile(string targetFilePath)
        {
            var path = _theme.ExportProfile(_profile.Id, targetFilePath);
            MessageInfo.ShowMessage("已导出", "皮肤已导出到：" + path + "（不含未保存修改）。");
        }

        /// <summary>从皮肤文件导入并应用。</summary>
        public void ImportProfile(string sourceFilePath)
        {
            var imported = _theme.ImportProfile(sourceFilePath);
            LoadFromSaved();
            MessageInfo.ShowMessage("已导入", $"已导入并应用皮肤「{imported.Name}」。");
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
                MessageInfo.ShowMessage(
                    "键名无效",
                    "自定义控件键需以 control. 开头，例如 control.button.primary。",
                    InfoBarSeverity.Warning);
                return;
            }

            key = key.ToLowerInvariant();
            var scope = Scopes.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
            if (scope is null)
            {
                scope = new SettingsScopeOption(key, "控件 / " + key, false);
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
