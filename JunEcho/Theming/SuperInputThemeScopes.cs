using System.Runtime.CompilerServices;

using CommonModel.Theming;

namespace JunEcho.Theming
{
    /// <summary>
    /// 超级输入浮窗主题作用域与内置皮肤默认样式。
    /// 只注册本模块的键与默认值，解析顺序与回退规则仍由主题引擎统一决定。
    /// </summary>
    internal static class SuperInputThemeScopes
    {
        /// <summary>候选行默认行高（DIP）；注册默认值与运行时回退共用同一来源。</summary>
        public const double DefaultCandidateRowHeight = 34;

        /// <summary>候选行默认内边距（DIP）；注册默认值与运行时回退共用同一来源。</summary>
        public const double DefaultCandidateContentPadding = 6;

        [ModuleInitializer]
        internal static void Register()
        {
            ThemeCatalog.RegisterScopes(
                regions:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.RegionOverlay, "超级输入浮窗")
                ],
                controls:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("superinput.candidate"), "候选行")
                ]);

            ThemeCatalog.RegisterProfileDefaults(ApplyProfileDefaults);
        }

        /// <summary>内置皮肤创建时写入候选行度量（浅色皮肤原本未写入，保持一致）。</summary>
        private static void ApplyProfileDefaults(ThemeProfile profile, ThemePresetKind preset, bool fillEmptyOnly)
        {
            if (preset is not (ThemePresetKind.Dark or ThemePresetKind.Glass or ThemePresetKind.Wallpaper))
            {
                return;
            }

            var entry = profile.EnsureControl(ThemeKeys.ControlInstance("superinput.candidate"), "候选行");
            if (fillEmptyOnly && !entry.Style.IsEmpty)
            {
                return;
            }

            entry.Style.ItemHeight = DefaultCandidateRowHeight;
            entry.Style.ContentPadding = DefaultCandidateContentPadding;
        }
    }
}
