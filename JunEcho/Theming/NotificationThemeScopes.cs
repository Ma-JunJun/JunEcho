using System.Runtime.CompilerServices;

using CommonModel.Theming;

namespace JunEcho.Theming
{
    /// <summary>
    /// 通知提示主题作用域与内置皮肤默认样式。
    /// 只注册本模块的键与默认值，解析顺序与回退规则仍由主题引擎统一决定。
    /// </summary>
    internal static class NotificationThemeScopes
    {
        [ModuleInitializer]
        internal static void Register()
        {
            ThemeCatalog.RegisterScopes(
                regions:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.RegionNotification, "通知提示")
                ],
                controls:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("notification.info"), "通知-信息"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("notification.success"), "通知-成功"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("notification.warning"), "通知-警告"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("notification.error"), "通知-错误")
                ]);

            ThemeCatalog.RegisterProfileDefaults(ApplyProfileDefaults);
        }

        /// <summary>内置皮肤创建时写入通知表面与级别强调色；级别色走 Icon 槽，不新增槽位。</summary>
        private static void ApplyProfileDefaults(ThemeProfile profile, ThemePresetKind preset, bool fillEmptyOnly)
        {
            switch (preset)
            {
                case ThemePresetKind.Dark:
                    Apply(profile, "#F21F1F1F", "#33FFFFFF", 8,
                        "#FF4CC2FF", "#FF6BD48A", "#FFF2C14E", "#FFFF6B6B", fillEmptyOnly);
                    break;

                case ThemePresetKind.Light:
                    Apply(profile, "#FFF9F9F9", "#22000000", 8,
                        "#FF0067C0", "#FF107C10", "#FF9D5D00", "#FFC42B1C", fillEmptyOnly);
                    break;

                case ThemePresetKind.Glass:
                    Apply(profile, "#E61F1F1F", "#4DFFFFFF", 12,
                        "#FF66D9FF", "#FF7DE0A6", "#FFFFD166", "#FFFF8A80", fillEmptyOnly);
                    break;

                case ThemePresetKind.Wallpaper:
                    Apply(profile, "#F21F1F1F", "#4DFFFFFF", 8,
                        "#FF7FD1FF", "#FF7DE0A6", "#FFFFD166", "#FFFF8A80", fillEmptyOnly);
                    break;
            }
        }

        private static void Apply(
            ThemeProfile profile,
            string background,
            string border,
            double cornerRadius,
            string info,
            string success,
            string warning,
            string error,
            bool fillEmptyOnly)
        {
            var region = profile.EnsureRegion(ThemeKeys.RegionNotification, "通知提示");
            if (!fillEmptyOnly || region.Style.IsEmpty)
            {
                region.Style.SetColor(ThemeColorSlot.Background, background);
                region.Style.SetColor(ThemeColorSlot.Border, border);
                region.Style.CornerRadius = cornerRadius;
            }

            SetLevel(profile, "notification.info", "通知-信息", info, fillEmptyOnly);
            SetLevel(profile, "notification.success", "通知-成功", success, fillEmptyOnly);
            SetLevel(profile, "notification.warning", "通知-警告", warning, fillEmptyOnly);
            SetLevel(profile, "notification.error", "通知-错误", error, fillEmptyOnly);
        }

        private static void SetLevel(
            ThemeProfile profile,
            string instanceKey,
            string displayName,
            string iconColor,
            bool fillEmptyOnly)
        {
            var entry = profile.EnsureControl(ThemeKeys.ControlInstance(instanceKey), displayName);
            if (fillEmptyOnly && !entry.Style.IsEmpty)
            {
                return;
            }

            entry.Style.SetColor(ThemeColorSlot.Icon, iconColor);
            entry.Style.ItemHeight = ThemeCatalog.DefaultNotificationMinHeight;
            entry.Style.ContentPadding = ThemeCatalog.DefaultNotificationContentPadding;
        }
    }
}
