namespace CommonModel.Theming
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// 皮肤文档：持久化的根对象（单个 JSON 文件）。
    /// 支持多套命名皮肤与导入/导出（导入导出直接序列化 ThemeProfile）。
    /// </summary>
    public sealed class ThemeProfileDocument
    {
        /// <summary>当前程序支持的配置结构版本。</summary>
        public const int CurrentSchemaVersion = 2;

        /// <summary>结构版本号，便于未来迁移。</summary>
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        /// <summary>当前生效的皮肤 Id。</summary>
        public string? ActiveProfileId { get; set; }

        /// <summary>全部皮肤。</summary>
        public List<ThemeProfile> Profiles { get; set; } = new();

        /// <summary>保留未知字段，避免旧版本程序回写时丢字段。</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extensions { get; set; }

        public ThemeProfile? Find(string? id)
            => string.IsNullOrWhiteSpace(id)
                ? null
                : Profiles.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>取当前生效皮肤；不存在时回退到第一套，仍为空则创建默认皮肤。</summary>
        public ThemeProfile ActiveOrDefault()
        {
            var profile = Find(ActiveProfileId) ?? Profiles.FirstOrDefault();
            if (profile is null)
            {
                profile = ThemeCatalog.CreateDefaultProfile();
                Profiles.Add(profile);
                ActiveProfileId = profile.Id;
            }
            return profile;
        }

        /// <summary>按 Id 插入或替换一套皮肤。</summary>
        public void Upsert(ThemeProfile profile)
        {
            var index = Profiles.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                Profiles[index] = profile;
            }
            else
            {
                Profiles.Add(profile);
            }
        }

        public ThemeProfileDocument Clone() => new()
        {
            SchemaVersion = SchemaVersion,
            ActiveProfileId = ActiveProfileId,
            Profiles = Profiles.Select(p => p.Clone()).ToList(),
            Extensions = Extensions is null
                ? null
                : new Dictionary<string, JsonElement>(Extensions)
        };
    }
}
