using System;
using System.Collections.Generic;

namespace CommonModel.Theming
{
    /// <summary>
    /// 一套面向普通用户的公共配色方案。
    /// 只描述六个语义色，设置页选方案时整组写入当前皮肤的全局层；
    /// 后续新增方案只需在 <see cref="ThemeCatalog.PalettePresets"/> 增加一条数据。
    /// </summary>
    public sealed class ThemePalettePreset
    {
        public ThemePalettePreset(
            string id,
            string name,
            string background,
            string foreground,
            string border,
            string primary,
            string secondary,
            string accent)
        {
            Id = id;
            Name = name;
            Colors = new Dictionary<ThemeColorSlot, string>
            {
                [ThemeColorSlot.Background] = background,
                [ThemeColorSlot.Foreground] = foreground,
                [ThemeColorSlot.Border] = border,
                [ThemeColorSlot.SelectedBackground] = primary,
                [ThemeColorSlot.HoverBackground] = secondary,
                [ThemeColorSlot.Accent] = accent
            };
        }

        /// <summary>稳定标识，用于匹配当前皮肤是否等于该方案。</summary>
        public string Id { get; }

        /// <summary>方案显示名。</summary>
        public string Name { get; }

        /// <summary>六个语义色：#AARRGGBB。</summary>
        public IReadOnlyDictionary<ThemeColorSlot, string> Colors { get; }
    }
}
