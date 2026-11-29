using System.Text.Json;

namespace CommonModel.Theming
{
    using CommonModel.Common;

    /// <summary>
    /// <see cref="IThemeProfileExchange"/> 的 JSON 实现：单套皮肤的导入/导出。
    /// 导出使用临时文件 + 原子替换；导入做结构规范化并补齐内置作用域条目。
    /// </summary>
    public sealed class JsonThemeProfileExchange : IThemeProfileExchange
    {
        /// <summary>把一套皮肤导出为 JSON 文件，已存在时覆盖。</summary>
        public void Export(ThemeProfile profile, string destinationFile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentException.ThrowIfNullOrWhiteSpace(destinationFile);

            // 导出规范化后的副本，避免修改调用方正在编辑的皮肤。
            var exportProfile = Normalize(profile.Clone());
            var json = ThemeJson.Serialize(exportProfile);

            var fullPath = Path.GetFullPath(destinationFile);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, fullPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    TryDelete(tempPath);
                }
            }
        }

        /// <summary>从 JSON 文件导入一套皮肤。</summary>
        public ThemeProfile Import(string sourceFile)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);

            var fullPath = Path.GetFullPath(sourceFile);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("皮肤文件不存在。", fullPath)
                    .WithLocalization("SettingsPage_ImportFailed_NotFound");
            }

            var json = File.ReadAllText(fullPath);

            ThemeProfile? profile;
            try
            {
                profile = ThemeJson.Deserialize<ThemeProfile>(json);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                throw new InvalidDataException($"皮肤文件格式无效：{fullPath}", ex)
                    .WithLocalization("SettingsPage_ImportFailed_InvalidJson");
            }

            if (profile is null)
            {
                throw new InvalidDataException($"皮肤文件内容为空：{fullPath}")
                    .WithLocalization("SettingsPage_ImportFailed_Empty");
            }

            return Normalize(profile);
        }

        private static ThemeProfile Normalize(ThemeProfile profile)
        {
            // JSON 中显式 null 可能覆盖掉属性初始值，这里统一补齐结构。
            profile.Global ??= new ThemeStyleOverride();
            profile.Window ??= new ThemeWindowOverride();
            profile.Regions ??= new List<ThemeScopeEntry>();
            profile.Controls ??= new List<ThemeScopeEntry>();

            if (string.IsNullOrWhiteSpace(profile.Id))
            {
                profile.Id = "custom";
            }

            if (string.IsNullOrWhiteSpace(profile.Name))
            {
                profile.Name = profile.Id;
            }

            NormalizeColors(profile.Global);
            NormalizeColors(profile.Window);

            foreach (var entry in profile.Regions.Concat(profile.Controls))
            {
                entry.Style ??= new ThemeStyleOverride();
                NormalizeColors(entry.Style);
            }

            ThemeCatalog.EnsureScopes(profile);
            return profile;
        }

        private static void NormalizeColors(ThemeStyleOverride style)
        {
            if (style.Colors is null)
            {
                style.Colors = new Dictionary<ThemeColorSlot, string>();
                return;
            }

            foreach (var slot in style.Colors.Keys.ToList())
            {
                var hex = style.Colors[slot];
                if (string.IsNullOrWhiteSpace(hex))
                {
                    style.Colors.Remove(slot);
                }
                else
                {
                    style.Colors[slot] = ThemeJson.NormalizeColor(hex);
                }
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 临时文件清理失败不影响导出结果。
            }
        }
    }
}
