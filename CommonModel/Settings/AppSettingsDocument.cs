using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CommonModel.Settings
{
    /// <summary>
    /// app-settings.json 的根结构。新增设置项只需增加属性，
    /// 序列化/存储实现无需改动；未知字段通过扩展数据原样保留。
    /// </summary>
    public sealed class AppSettingsDocument
    {
        /// <summary>当前程序支持的配置结构版本。</summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>结构版本号，便于未来迁移。</summary>
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        /// <summary>是否启用自动吸附。缺省视为 true。</summary>
        public bool AdsorptionEnabled { get; set; } = true;

        /// <summary>允许吸附的窗口过滤项；为空表示不限制。</summary>
        public List<string> AdsorptionWhitelist { get; set; } = new();

        /// <summary>禁止吸附的窗口过滤项；默认排除系统窗口与开发工具。</summary>
        public List<string> AdsorptionBlacklist { get; set; } = new(AdsorptionFilterDefaults.Blacklist);

        /// <summary>保留未知字段，避免旧版本回写时丢失新版本设置。</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extensions { get; set; }
    }

    /// <summary>
    /// 吸附过滤的默认值，供配置文档与界面共用。
    /// </summary>
    public static class AdsorptionFilterDefaults
    {
        public static IReadOnlyList<string> Blacklist { get; } = new[]
        {
            "Explorer.EXE", "System", "Visual", "Debug"
        };
    }
}
