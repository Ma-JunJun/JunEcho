namespace CommonModel.Theming
{
    /// <summary>
    /// 层级解析器（纯逻辑、与 UI 框架无关，可被 Test 直接回归）。
    /// 解析顺序：Global → Window → Region → Control(Type) → Control(Instance)，
    /// 后出现的非空值覆盖前面的值。
    /// </summary>
    public static class ThemeResolver
    {
        /// <summary>
        /// 解析指定作用域的有效样式。
        /// </summary>
        /// <param name="profile">皮肤。</param>
        /// <param name="regionKey">区域/页面键，可为 null。</param>
        /// <param name="controlKey">控件实例/变体键，可为 null。</param>
        /// <param name="controlTypeKey">控件类型键（ThemeKeys.ControlType），可为 null。</param>
        /// <param name="includeWindowLayer">
        /// 是否包含窗口层。独立浮层（region.overlay）传 false，避免继承主窗口背景/材质。
        /// </param>
        public static ResolvedThemeStyle Resolve(
            ThemeProfile profile,
            string? regionKey = null,
            string? controlKey = null,
            string? controlTypeKey = null,
            bool includeWindowLayer = true)
        {
            ArgumentNullException.ThrowIfNull(profile);

            var layers = new List<(ThemeLayer, ThemeStyleOverride)>(5)
            {
                (ThemeLayer.Global, profile.Global)
            };
            if (includeWindowLayer)
            {
                layers.Add((ThemeLayer.Window, profile.Window));
            }

            var region = profile.FindRegion(regionKey);
            if (region is not null)
            {
                layers.Add((ThemeLayer.Region, region.Style));
            }

            var typeEntry = profile.FindControl(controlTypeKey);
            if (typeEntry is not null)
            {
                layers.Add((ThemeLayer.Control, typeEntry.Style));
            }

            var instanceEntry = profile.FindControl(controlKey);
            if (instanceEntry is not null &&
                !string.Equals(instanceEntry.Key, typeEntry?.Key, StringComparison.OrdinalIgnoreCase))
            {
                layers.Add((ThemeLayer.Control, instanceEntry.Style));
            }

            return new ResolvedThemeStyle(layers);
        }

        /// <summary>解析窗口层样式。</summary>
        public static ResolvedWindowStyle ResolveWindow(ThemeProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            return new ResolvedWindowStyle(profile, Resolve(profile));
        }
    }
}
