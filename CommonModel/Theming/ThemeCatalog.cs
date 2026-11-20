using CommonModel.Common.Enums;

namespace CommonModel.Theming
{
    /// <summary>
    /// 内置皮肤与默认作用域清单。设置页据此渲染编辑项，其它会话据此取稳定 key。
    /// </summary>
    public static class ThemeCatalog
    {
        /// <summary>作用域描述。</summary>
        public sealed record ScopeDescriptor(string Key, string DisplayName);

        /// <summary>默认字号。</summary>
        public const double DefaultFontSize = 14d;

        /// <summary>
        /// 内置公共配色方案。新增方案只加数据，不写进 XAML。
        /// 语义：主配色=选中区域/次级面板（SelectedBackground），副色=悬停反馈（HoverBackground），强调色=Accent。
        /// </summary>
        public static IReadOnlyList<ThemePalettePreset> PalettePresets { get; } = new[]
        {
            new ThemePalettePreset(
                "dark-default", "深色默认",
                background: "#CC1F1F1F", foreground: "#FFF2F2F2", border: "#33FFFFFF",
                primary: "#334CC2FF", secondary: "#1AFFFFFF", accent: "#FF4CC2FF"),
            new ThemePalettePreset(
                "light", "浅色明亮",
                background: "#FFF3F3F3", foreground: "#FF1A1A1A", border: "#22000000",
                primary: "#1A0067C0", secondary: "#14000000", accent: "#FF0067C0"),
            new ThemePalettePreset(
                "low-saturation", "低饱和",
                background: "#FF2B2F33", foreground: "#FFD8DEE3", border: "#33AAB4BE",
                primary: "#338C9AA6", secondary: "#1FAAB4BE", accent: "#FF8FA6B8"),
            new ThemePalettePreset(
                "high-contrast", "高对比",
                background: "#FF000000", foreground: "#FFFFFFFF", border: "#FFFFFFFF",
                primary: "#FF0043CE", secondary: "#FF262626", accent: "#FFFFD400"),
            new ThemePalettePreset(
                "eye-care", "护眼绿",
                background: "#FFCCE8CF", foreground: "#FF1F3A25", border: "#33406B45",
                primary: "#33327A46", secondary: "#1F327A46", accent: "#FF2E7D32")
        };

        private static readonly object _scopeLock = new();
        private static readonly Dictionary<string, ScopeDescriptor> _registeredRegions = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, ScopeDescriptor> _registeredControls = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 注册额外的区域/控件作用域（幂等：同 Key 大小写不敏感跳过）。
        /// 注册后由 ThemeCatalog.EnsureScopes 合并进已加载皮肤，ThemeResourceBridge 会为其生成 token 键。
        /// </summary>
        public static void RegisterScopes(
            IEnumerable<ScopeDescriptor>? regions = null,
            IEnumerable<ScopeDescriptor>? controls = null)
        {
            lock (_scopeLock)
            {
                AddScopes(_registeredRegions, regions);
                AddScopes(_registeredControls, controls);
            }
        }

        /// <summary>已注册的额外区域作用域（快照）。</summary>
        public static IReadOnlyList<ScopeDescriptor> RegisteredRegions
        {
            get
            {
                lock (_scopeLock)
                {
                    return _registeredRegions.Values.ToList();
                }
            }
        }

        /// <summary>已注册的额外控件作用域（快照）。</summary>
        public static IReadOnlyList<ScopeDescriptor> RegisteredControls
        {
            get
            {
                lock (_scopeLock)
                {
                    return _registeredControls.Values.ToList();
                }
            }
        }

        private static void AddScopes(Dictionary<string, ScopeDescriptor> target, IEnumerable<ScopeDescriptor>? scopes)
        {
            if (scopes is null)
            {
                return;
            }

            foreach (var scope in scopes)
            {
                if (string.IsNullOrWhiteSpace(scope.Key) ||
                    DefaultRegions.Any(r => string.Equals(r.Key, scope.Key, StringComparison.OrdinalIgnoreCase)) ||
                    DefaultControls.Any(c => string.Equals(c.Key, scope.Key, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                target.TryAdd(scope.Key, scope);
            }
        }

        /// <summary>设置页可选的常见字体。</summary>
        public static IReadOnlyList<string> CommonFontFamilies { get; } = new[]
        {
            "Segoe UI Variable Text",
            "Segoe UI",
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "SimSun",
            "SimHei",
            "Consolas",
            "Cascadia Code"
        };

        /// <summary>默认区域/页面作用域。</summary>
        public static IReadOnlyList<ScopeDescriptor> DefaultRegions { get; } = new[]
        {
            new ScopeDescriptor(ThemeKeys.RegionNavigation, "导航栏"),
            new ScopeDescriptor(ThemeKeys.RegionContent, "内容区"),
            new ScopeDescriptor(ThemeKeys.RegionTitleBar, "标题栏"),
            new ScopeDescriptor(ThemeKeys.RegionOverlay, "超级输入浮窗"),
            new ScopeDescriptor(ThemeKeys.RegionNotification, "通知提示"),
            new ScopeDescriptor(ThemeKeys.Page("script"), "脚本页"),
            new ScopeDescriptor(ThemeKeys.Page(PageTag.SETTINGS), "设置页"),
            new ScopeDescriptor(ThemeKeys.Page(PageTag.EMOJI), "表情页"),
            // 历史别名：脚本页的导航 tag 为 custom，保留该键便于旧配置继续生效。
            new ScopeDescriptor(ThemeKeys.Page(PageTag.CUSTOM), "脚本页（兼容键）")
        };

        /// <summary>默认控件类型作用域（key 为 ThemeKeys.ControlType）。</summary>
        public static IReadOnlyList<ScopeDescriptor> DefaultControls { get; } = new[]
        {
            new ScopeDescriptor(ThemeKeys.ControlType("Button"), "按钮"),
            new ScopeDescriptor(ThemeKeys.ControlType("TextBox"), "输入框"),
            new ScopeDescriptor(ThemeKeys.ControlType("ToggleSwitch"), "开关"),
            new ScopeDescriptor(ThemeKeys.ControlType("Slider"), "滑块"),
            new ScopeDescriptor(ThemeKeys.ControlType("ComboBox"), "下拉框"),
            new ScopeDescriptor(ThemeKeys.ControlType("CheckBox"), "复选框"),
            new ScopeDescriptor(ThemeKeys.ControlType("RadioButton"), "单选框"),
            new ScopeDescriptor(ThemeKeys.ControlType("NavigationView"), "导航视图"),
            new ScopeDescriptor(ThemeKeys.ControlType("NavigationViewItem"), "导航项"),
            new ScopeDescriptor(ThemeKeys.ControlType("ListViewItem"), "列表项"),
            new ScopeDescriptor(ThemeKeys.ControlType("TreeViewItem"), "树节点"),
            new ScopeDescriptor(ThemeKeys.ControlType("Expander"), "折叠面板"),
            new ScopeDescriptor(ThemeKeys.ControlType("InfoBar"), "提示条"),
            new ScopeDescriptor(ThemeKeys.ControlType("TextBlock"), "文本"),
            // Emoji 页专用实例作用域（字体键由 ThemeResourceBridge 生成）
            new ScopeDescriptor(ThemeKeys.ControlInstance("emoji.tooltip.tags"), "表情提示标签"),
            new ScopeDescriptor(ThemeKeys.ControlInstance("emoji.group.header"), "表情分组标题"),
            new ScopeDescriptor(ThemeKeys.ControlInstance("emoji.group.zoomout"), "表情缩放标题"),
            // 超级输入浮窗候选行：独立实例键，不跟随主列表改色
            new ScopeDescriptor(ThemeKeys.ControlInstance("superinput.candidate"), "候选行"),
            // 通知提示：按级别区分的实例键，Icon 槽承载级别强调色
            new ScopeDescriptor(ThemeKeys.ControlInstance("notification.info"), "通知-信息"),
            new ScopeDescriptor(ThemeKeys.ControlInstance("notification.success"), "通知-成功"),
            new ScopeDescriptor(ThemeKeys.ControlInstance("notification.warning"), "通知-警告"),
            new ScopeDescriptor(ThemeKeys.ControlInstance("notification.error"), "通知-错误")
        };

        /// <summary>候选行默认行高（DIP），引擎默认数据源。</summary>
        public const double DefaultCandidateRowHeight = 34;

        /// <summary>候选行默认内边距（DIP），引擎默认数据源。</summary>
        public const double DefaultCandidateContentPadding = 6;

        /// <summary>通知条目默认行高（DIP），取自统一尺寸来源。</summary>
        public const double DefaultNotificationMinHeight = NotificationMetrics.ItemHeight;

        /// <summary>通知条目默认内边距（DIP），取自统一尺寸来源。</summary>
        public const double DefaultNotificationContentPadding = NotificationMetrics.ContentPadding;

        /// <summary>全部颜色槽位。</summary>
        public static IReadOnlyList<ThemeColorSlot> AllSlots { get; } =
            Enum.GetValues<ThemeColorSlot>();

        /// <summary>颜色槽位的中文名称。</summary>
        public static string GetSlotDisplayName(ThemeColorSlot slot) => slot switch
        {
            ThemeColorSlot.Background => "背景",
            ThemeColorSlot.Foreground => "前景",
            ThemeColorSlot.Border => "边框",
            ThemeColorSlot.Accent => "强调色",
            ThemeColorSlot.HoverBackground => "悬停背景",
            ThemeColorSlot.PressedBackground => "按下背景",
            ThemeColorSlot.SelectedBackground => "选中背景",
            ThemeColorSlot.SelectedForeground => "选中前景",
            ThemeColorSlot.DisabledForeground => "禁用前景",
            ThemeColorSlot.PlaceholderForeground => "占位文本",
            ThemeColorSlot.Icon => "图标",
            _ => slot.ToString()
        };

        /// <summary>内置默认皮肤（深色）。</summary>
        public static ThemeProfile CreateDefaultProfile() => CreateDarkProfile();

        /// <summary>创建空白皮肤（只有结构，无任何覆盖）。</summary>
        public static ThemeProfile CreateBlankProfile(string id, string name)
        {
            var profile = new ThemeProfile { Id = id, Name = name };
            EnsureScopes(profile);
            return profile;
        }

        /// <summary>补齐内置作用域条目（用于旧配置文件或新建皮肤）。</summary>
        public static void EnsureScopes(ThemeProfile profile)
            => EnsureScopes(profile, null, null);

        /// <summary>
        /// 补齐作用域条目：内置页面/区域 + 调用方追加的区域与实例键。
        /// 实例键（如 page.script.tree、control.button.primary）可随时注册，解析时未注册的键会安全回退父层。
        /// </summary>
        public static void EnsureScopes(
            ThemeProfile profile,
            IEnumerable<ScopeDescriptor>? extraRegions,
            IEnumerable<ScopeDescriptor>? extraControls)
        {
            ArgumentNullException.ThrowIfNull(profile);

            foreach (var region in DefaultRegions
                .Concat(RegisteredRegions)
                .Concat(extraRegions ?? Array.Empty<ScopeDescriptor>()))
            {
                profile.EnsureRegion(region.Key, region.DisplayName);
            }
            foreach (var control in DefaultControls
                .Concat(RegisteredControls)
                .Concat(extraControls ?? Array.Empty<ScopeDescriptor>()))
            {
                profile.EnsureControl(control.Key, control.DisplayName);
            }
        }

        /// <summary>深色皮肤。</summary>
        public static ThemeProfile CreateDarkProfile()
        {
            var profile = CreateBlankProfile("dark", "深色");
            profile.Variant = ThemeVariant.Dark;

            SetColors(profile.Global,
                (ThemeColorSlot.Background, "#CC1F1F1F"),
                (ThemeColorSlot.Foreground, "#FFF2F2F2"),
                (ThemeColorSlot.Border, "#33FFFFFF"),
                (ThemeColorSlot.Accent, "#FF4CC2FF"),
                (ThemeColorSlot.HoverBackground, "#1AFFFFFF"),
                (ThemeColorSlot.PressedBackground, "#26FFFFFF"),
                (ThemeColorSlot.SelectedBackground, "#334CC2FF"),
                (ThemeColorSlot.SelectedForeground, "#FFFFFFFF"),
                (ThemeColorSlot.DisabledForeground, "#66FFFFFF"),
                (ThemeColorSlot.PlaceholderForeground, "#99FFFFFF"),
                (ThemeColorSlot.Icon, "#FFF2F2F2"));
            profile.Global.Font = new ThemeFontSpec { Family = "Segoe UI Variable Text", Size = DefaultFontSize, Weight = 400 };
            profile.Global.CornerRadius = 8;
            profile.Global.BorderThickness = 1;

            profile.Window.Surface = ThemeSurfaceKind.Acrylic;
            // 默认保持系统亚克力外观，不额外着色；由用户自行调整窗口背景。
            profile.Window.SetColor(ThemeColorSlot.Background, "#001F1F1F");
            profile.Window.CornerRadius = 8;
            profile.Window.Opacity = 1;

            SetRegion(profile, ThemeKeys.RegionNavigation, ThemeColorSlot.Background, "#801F1F1F");
            SetRegion(profile, ThemeKeys.RegionNavigation, ThemeColorSlot.Foreground, "#FFF2F2F2");
            SetRegion(profile, ThemeKeys.RegionContent, ThemeColorSlot.Background, "#B31F1F1F");
            SetRegion(profile, ThemeKeys.RegionTitleBar, ThemeColorSlot.Background, "#001F1F1F");

            // Emoji 页现有悬停/选中色，保持迁移前后一致。
            var emojiDark = ThemeKeys.Page(PageTag.EMOJI);
            SetRegion(profile, emojiDark, ThemeColorSlot.HoverBackground, "#0EA5E97D");
            SetRegion(profile, emojiDark, ThemeColorSlot.SelectedBackground, "#1A0EA5E9");

            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Background, "#33FFFFFF");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Foreground, "#FFF2F2F2");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Border, "#33FFFFFF");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.HoverBackground, "#4DFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.PressedBackground, "#66FFFFFF");
            SetControlCorner(profile, ThemeKeys.ControlType("Button"), 6);

            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Background, "#1AFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Border, "#4DFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.PlaceholderForeground, "#99FFFFFF");
            SetControlCorner(profile, ThemeKeys.ControlType("TextBox"), 6);

            SetControl(profile, ThemeKeys.ControlType("ToggleSwitch"), ThemeColorSlot.Accent, "#FF4CC2FF");
            SetControl(profile, ThemeKeys.ControlType("Slider"), ThemeColorSlot.Accent, "#FF4CC2FF");
            SetControl(profile, ThemeKeys.ControlType("ComboBox"), ThemeColorSlot.Background, "#1AFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("ComboBox"), ThemeColorSlot.Border, "#4DFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("ListViewItem"), ThemeColorSlot.SelectedBackground, "#334CC2FF");
            SetControl(profile, ThemeKeys.ControlType("ListViewItem"), ThemeColorSlot.SelectedForeground, "#FFFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("NavigationViewItem"), ThemeColorSlot.SelectedBackground, "#334CC2FF");
            SetControl(profile, ThemeKeys.ControlType("TextBlock"), ThemeColorSlot.Foreground, "#FFF2F2F2");

            SetControlFont(profile, ThemeKeys.ControlInstance("emoji.tooltip.tags"), 12, null);
            SetControlFont(profile, ThemeKeys.ControlInstance("emoji.group.header"), 16, 600);
            SetControlFont(profile, ThemeKeys.ControlInstance("emoji.group.zoomout"), 18, null);

            ApplyCandidateMetrics(profile);
            ApplyNotificationDefaults(
                profile,
                "#F21F1F1F",
                "#33FFFFFF",
                8,
                "#FF4CC2FF",
                "#FF6BD48A",
                "#FFF2C14E",
                "#FFFF6B6B");

            return profile;
        }

        /// <summary>浅色皮肤。</summary>
        public static ThemeProfile CreateLightProfile()
        {
            var profile = CreateBlankProfile("light", "浅色");
            profile.Variant = ThemeVariant.Light;

            SetColors(profile.Global,
                (ThemeColorSlot.Background, "#EEF3F3F3"),
                (ThemeColorSlot.Foreground, "#FF1A1A1A"),
                (ThemeColorSlot.Border, "#22000000"),
                (ThemeColorSlot.Accent, "#FF0067C0"),
                (ThemeColorSlot.HoverBackground, "#0A000000"),
                (ThemeColorSlot.PressedBackground, "#14000000"),
                (ThemeColorSlot.SelectedBackground, "#1A0067C0"),
                (ThemeColorSlot.SelectedForeground, "#FF003A66"),
                (ThemeColorSlot.DisabledForeground, "#66000000"),
                (ThemeColorSlot.PlaceholderForeground, "#99000000"),
                (ThemeColorSlot.Icon, "#FF1A1A1A"));
            profile.Global.Font = new ThemeFontSpec { Family = "Segoe UI Variable Text", Size = DefaultFontSize, Weight = 400 };
            profile.Global.CornerRadius = 8;
            profile.Global.BorderThickness = 1;

            profile.Window.Surface = ThemeSurfaceKind.Acrylic;
            profile.Window.SetColor(ThemeColorSlot.Background, "#99FFFFFF");
            profile.Window.CornerRadius = 8;
            profile.Window.Opacity = 1;

            SetRegion(profile, ThemeKeys.RegionNavigation, ThemeColorSlot.Background, "#80FFFFFF");
            SetRegion(profile, ThemeKeys.RegionContent, ThemeColorSlot.Background, "#B3F3F3F3");
            SetRegion(profile, ThemeKeys.RegionTitleBar, ThemeColorSlot.Background, "#00FFFFFF");

            var emojiLight = ThemeKeys.Page(PageTag.EMOJI);
            SetRegion(profile, emojiLight, ThemeColorSlot.HoverBackground, "#0F0EA5E9");
            SetRegion(profile, emojiLight, ThemeColorSlot.SelectedBackground, "#1A0EA5E9");

            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Background, "#0F000000");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Foreground, "#FF1A1A1A");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Border, "#22000000");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.HoverBackground, "#1A000000");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.PressedBackground, "#26000000");
            SetControlCorner(profile, ThemeKeys.ControlType("Button"), 6);

            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Background, "#FFFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Border, "#33000000");
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.PlaceholderForeground, "#99000000");
            SetControlCorner(profile, ThemeKeys.ControlType("TextBox"), 6);

            SetControl(profile, ThemeKeys.ControlType("ToggleSwitch"), ThemeColorSlot.Accent, "#FF0067C0");
            SetControl(profile, ThemeKeys.ControlType("Slider"), ThemeColorSlot.Accent, "#FF0067C0");
            SetControl(profile, ThemeKeys.ControlType("ComboBox"), ThemeColorSlot.Background, "#FFFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("ComboBox"), ThemeColorSlot.Border, "#33000000");
            SetControl(profile, ThemeKeys.ControlType("ListViewItem"), ThemeColorSlot.SelectedBackground, "#1A0067C0");
            SetControl(profile, ThemeKeys.ControlType("ListViewItem"), ThemeColorSlot.SelectedForeground, "#FF003A66");
            SetControl(profile, ThemeKeys.ControlType("NavigationViewItem"), ThemeColorSlot.SelectedBackground, "#1A0067C0");
            SetControl(profile, ThemeKeys.ControlType("TextBlock"), ThemeColorSlot.Foreground, "#FF1A1A1A");

            SetControlFont(profile, ThemeKeys.ControlInstance("emoji.tooltip.tags"), 12, null);
            SetControlFont(profile, ThemeKeys.ControlInstance("emoji.group.header"), 16, 600);
            SetControlFont(profile, ThemeKeys.ControlInstance("emoji.group.zoomout"), 18, null);

            ApplyNotificationDefaults(
                profile,
                "#FFF9F9F9",
                "#22000000",
                8,
                "#FF0067C0",
                "#FF107C10",
                "#FF9D5D00",
                "#FFC42B1C");

            return profile;
        }

        /// <summary>透明玻璃皮肤（窗口透明 + 半透明控件）。</summary>
        public static ThemeProfile CreateGlassProfile()
        {
            var profile = CreateBlankProfile("glass", "透明玻璃");
            profile.Variant = ThemeVariant.Dark;

            SetColors(profile.Global,
                (ThemeColorSlot.Background, "#00000000"),
                (ThemeColorSlot.Foreground, "#FFFFFFFF"),
                (ThemeColorSlot.Border, "#4DFFFFFF"),
                (ThemeColorSlot.Accent, "#FF66D9FF"),
                (ThemeColorSlot.HoverBackground, "#1FFFFFFF"),
                (ThemeColorSlot.PressedBackground, "#33FFFFFF"),
                (ThemeColorSlot.SelectedBackground, "#4066D9FF"),
                (ThemeColorSlot.SelectedForeground, "#FFFFFFFF"),
                (ThemeColorSlot.DisabledForeground, "#66FFFFFF"),
                (ThemeColorSlot.PlaceholderForeground, "#99FFFFFF"),
                (ThemeColorSlot.Icon, "#FFFFFFFF"));
            profile.Global.Font = new ThemeFontSpec { Family = "Segoe UI Variable Text", Size = DefaultFontSize, Weight = 400 };
            profile.Global.CornerRadius = 12;

            profile.Window.Surface = ThemeSurfaceKind.Acrylic;
            profile.Window.SetColor(ThemeColorSlot.Background, "#4DFFFFFF");
            profile.Window.Opacity = 0.9;
            profile.Window.CornerRadius = 12;

            SetRegion(profile, ThemeKeys.RegionNavigation, ThemeColorSlot.Background, "#1AFFFFFF");
            SetRegion(profile, ThemeKeys.RegionContent, ThemeColorSlot.Background, "#00000000");
            SetRegion(profile, ThemeKeys.RegionTitleBar, ThemeColorSlot.Background, "#00FFFFFF");

            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Background, "#1FFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Border, "#4DFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.HoverBackground, "#33FFFFFF");
            SetControlCorner(profile, ThemeKeys.ControlType("Button"), 8);
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Background, "#1FFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Border, "#4DFFFFFF");
            SetControlCorner(profile, ThemeKeys.ControlType("TextBox"), 8);
            SetControl(profile, ThemeKeys.ControlType("TextBlock"), ThemeColorSlot.Foreground, "#FFFFFFFF");

            ApplyCandidateMetrics(profile);
            ApplyNotificationDefaults(
                profile,
                "#E61F1F1F",
                "#4DFFFFFF",
                12,
                "#FF66D9FF",
                "#FF7DE0A6",
                "#FFFFD166",
                "#FFFF8A80");

            return profile;
        }

        /// <summary>自定义背景皮肤（图片 + 半透明遮罩）。</summary>
        public static ThemeProfile CreateWallpaperProfile()
        {
            var profile = CreateBlankProfile("wallpaper", "自定义背景");
            profile.Variant = ThemeVariant.Dark;

            SetColors(profile.Global,
                (ThemeColorSlot.Background, "#40000000"),
                (ThemeColorSlot.Foreground, "#FFFFFFFF"),
                (ThemeColorSlot.Border, "#4DFFFFFF"),
                (ThemeColorSlot.Accent, "#FF7FD1FF"),
                (ThemeColorSlot.HoverBackground, "#1FFFFFFF"),
                (ThemeColorSlot.PressedBackground, "#33FFFFFF"),
                (ThemeColorSlot.SelectedBackground, "#407FD1FF"),
                (ThemeColorSlot.SelectedForeground, "#FFFFFFFF"),
                (ThemeColorSlot.DisabledForeground, "#66FFFFFF"),
                (ThemeColorSlot.PlaceholderForeground, "#99FFFFFF"),
                (ThemeColorSlot.Icon, "#FFFFFFFF"));
            profile.Global.Font = new ThemeFontSpec { Family = "Segoe UI Variable Text", Size = DefaultFontSize, Weight = 400 };
            profile.Global.CornerRadius = 8;

            profile.Window.Surface = ThemeSurfaceKind.Image;
            profile.Window.SetColor(ThemeColorSlot.Background, "#40000000");
            profile.Window.BackgroundImageOpacity = 1;
            profile.Window.CornerRadius = 8;

            SetRegion(profile, ThemeKeys.RegionNavigation, ThemeColorSlot.Background, "#40000000");
            SetRegion(profile, ThemeKeys.RegionContent, ThemeColorSlot.Background, "#26000000");
            SetRegion(profile, ThemeKeys.RegionTitleBar, ThemeColorSlot.Background, "#00000000");

            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Background, "#33FFFFFF");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.Border, "#4DFFFFFF");
            SetControl(profile, ThemeKeys.ControlType("Button"), ThemeColorSlot.HoverBackground, "#4DFFFFFF");
            SetControlCorner(profile, ThemeKeys.ControlType("Button"), 6);
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Background, "#26FFFFFF");
            SetControl(profile, ThemeKeys.ControlType("TextBox"), ThemeColorSlot.Border, "#4DFFFFFF");
            SetControlCorner(profile, ThemeKeys.ControlType("TextBox"), 6);
            SetControl(profile, ThemeKeys.ControlType("TextBlock"), ThemeColorSlot.Foreground, "#FFFFFFFF");

            ApplyCandidateMetrics(profile);
            ApplyNotificationDefaults(
                profile,
                "#F21F1F1F",
                "#4DFFFFFF",
                8,
                "#FF7FD1FF",
                "#FF7DE0A6",
                "#FFFFD166",
                "#FFFF8A80");

            return profile;
        }

        /// <summary>创建内置皮肤文档（深色为默认活动皮肤）。</summary>
        public static ThemeProfileDocument CreateDefaultDocument()
        {
            var document = new ThemeProfileDocument
            {
                ActiveProfileId = "dark"
            };
            document.Profiles.Add(CreateDarkProfile());
            document.Profiles.Add(CreateLightProfile());
            document.Profiles.Add(CreateGlassProfile());
            document.Profiles.Add(CreateWallpaperProfile());
            return document;
        }

        private static void SetColors(ThemeStyleOverride style, params (ThemeColorSlot Slot, string Hex)[] colors)
        {
            foreach (var (slot, hex) in colors)
            {
                style.SetColor(slot, hex);
            }
        }

        private static void SetRegion(ThemeProfile profile, string key, ThemeColorSlot slot, string hex)
        {
            var display = DefaultRegions.FirstOrDefault(r => string.Equals(r.Key, key, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? key;
            profile.EnsureRegion(key, display).Style.SetColor(slot, hex);
        }

        private static void SetControl(ThemeProfile profile, string key, ThemeColorSlot slot, string hex)
        {
            var display = DefaultControls.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? key;
            profile.EnsureControl(key, display).Style.SetColor(slot, hex);
        }

        private static void SetControlCorner(ThemeProfile profile, string key, double cornerRadius)
        {
            var display = DefaultControls.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? key;
            profile.EnsureControl(key, display).Style.CornerRadius = cornerRadius;
        }

        private static void SetControlFont(ThemeProfile profile, string key, double size, int? weight)
        {
            var display = DefaultControls.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? key;
            profile.EnsureControl(key, display).Style.Font = new ThemeFontSpec
            {
                Size = size,
                Weight = weight
            };
        }

        /// <summary>写入超级输入候选行的默认度量，只在内置皮肤数据源中出现一次。</summary>
        private static void ApplyCandidateMetrics(ThemeProfile profile)
        {
            var entry = profile.EnsureControl(
                ThemeKeys.ControlInstance("superinput.candidate"),
                "候选行");
            entry.Style.ItemHeight = DefaultCandidateRowHeight;
            entry.Style.ContentPadding = DefaultCandidateContentPadding;
        }

        /// <summary>写入通知提示的区域表面与级别强调色；级别色走 Icon 槽，不新增槽位。</summary>
        private static void ApplyNotificationDefaults(
            ThemeProfile profile,
            string background,
            string border,
            double cornerRadius,
            string info,
            string success,
            string warning,
            string error)
        {
            var region = profile.EnsureRegion(ThemeKeys.RegionNotification, "通知提示");
            region.Style.SetColor(ThemeColorSlot.Background, background);
            region.Style.SetColor(ThemeColorSlot.Border, border);
            region.Style.CornerRadius = cornerRadius;

            SetNotificationLevel(profile, "notification.info", "通知-信息", info);
            SetNotificationLevel(profile, "notification.success", "通知-成功", success);
            SetNotificationLevel(profile, "notification.warning", "通知-警告", warning);
            SetNotificationLevel(profile, "notification.error", "通知-错误", error);
        }

        private static void SetNotificationLevel(
            ThemeProfile profile,
            string instanceKey,
            string displayName,
            string iconColor)
        {
            var entry = profile.EnsureControl(ThemeKeys.ControlInstance(instanceKey), displayName);
            entry.Style.SetColor(ThemeColorSlot.Icon, iconColor);
            entry.Style.ItemHeight = DefaultNotificationMinHeight;
            entry.Style.ContentPadding = DefaultNotificationContentPadding;
        }
    }
}
