using System.Runtime.CompilerServices;

using CommonModel.Theming;

namespace JunEcho.Theming
{
    /// <summary>
    /// 表情页主题键常量。XAML 通过 x:Static 引用，避免字面量拼写漂移导致静默回退。
    /// </summary>
    public static class EmojiThemeKeys
    {
        /// <summary>表情页区域键。</summary>
        public const string Page = "page.emoji";

        /// <summary>表情提示标签。</summary>
        public const string TooltipTags = "control.emoji.tooltip.tags";

        /// <summary>表情分组标题。</summary>
        public const string GroupHeader = "control.emoji.group.header";

        /// <summary>表情缩放标题。</summary>
        public const string GroupZoomOut = "control.emoji.group.zoomout";
    }

    /// <summary>
    /// 表情页主题作用域与内置皮肤默认样式。
    /// 只注册本模块的键与默认值，解析顺序与回退规则仍由主题引擎统一决定。
    /// </summary>
    internal static class EmojiThemeScopes
    {
        private static readonly string PageKey = EmojiThemeKeys.Page;

        [ModuleInitializer]
        internal static void Register()
        {
            ThemeCatalog.RegisterScopes(
                regions:
                [
                    new ThemeCatalog.ScopeDescriptor(PageKey, "表情页")
                ],
                controls:
                [
                    new ThemeCatalog.ScopeDescriptor(EmojiThemeKeys.TooltipTags, "表情提示标签"),
                    new ThemeCatalog.ScopeDescriptor(EmojiThemeKeys.GroupHeader, "表情分组标题"),
                    new ThemeCatalog.ScopeDescriptor(EmojiThemeKeys.GroupZoomOut, "表情缩放标题")
                ]);

            ThemeCatalog.RegisterProfileDefaults(ApplyProfileDefaults);
        }

        /// <summary>内置皮肤创建时写入表情页的悬停/选中色与实例键字号。</summary>
        private static void ApplyProfileDefaults(ThemeProfile profile, ThemePresetKind preset, bool fillEmptyOnly)
        {
            if (preset is not (ThemePresetKind.Dark or ThemePresetKind.Light))
            {
                return;
            }

            SetRegion(
                profile,
                ThemeColorSlot.HoverBackground,
                preset == ThemePresetKind.Dark ? "#0EA5E97D" : "#0F0EA5E9",
                fillEmptyOnly);
            SetRegion(profile, ThemeColorSlot.SelectedBackground, "#1A0EA5E9", fillEmptyOnly);

            SetFont(profile, EmojiThemeKeys.TooltipTags, 12, null, fillEmptyOnly);
            SetFont(profile, EmojiThemeKeys.GroupHeader, 16, 600, fillEmptyOnly);
            SetFont(profile, EmojiThemeKeys.GroupZoomOut, 18, null, fillEmptyOnly);
        }

        private static void SetRegion(ThemeProfile profile, ThemeColorSlot slot, string hex, bool fillEmptyOnly)
        {
            var entry = profile.EnsureRegion(PageKey, "表情页");
            if (fillEmptyOnly && !entry.Style.IsEmpty)
            {
                return;
            }

            entry.Style.SetColor(slot, hex);
        }

        private static void SetFont(
            ThemeProfile profile,
            string instanceKey,
            double size,
            int? weight,
            bool fillEmptyOnly)
        {
            var entry = profile.EnsureControl(ThemeKeys.ControlInstance(instanceKey), GetDisplayName(instanceKey));
            if (fillEmptyOnly && !entry.Style.IsEmpty)
            {
                return;
            }

            entry.Style.Font = new ThemeFontSpec { Size = size, Weight = weight };
        }

        private static string GetDisplayName(string instanceKey) => instanceKey switch
        {
            EmojiThemeKeys.TooltipTags => "表情提示标签",
            EmojiThemeKeys.GroupHeader => "表情分组标题",
            EmojiThemeKeys.GroupZoomOut => "表情缩放标题",
            _ => instanceKey
        };
    }
}
