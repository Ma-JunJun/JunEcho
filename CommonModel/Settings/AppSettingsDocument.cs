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

        /// <summary>语言设置值：跟随系统。</summary>
        public const string SystemLanguage = "system";

        /// <summary>结构版本号，便于未来迁移。</summary>
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        /// <summary>是否启用自动吸附。缺省视为 true。</summary>
        public bool AdsorptionEnabled { get; set; } = true;

        /// <summary>
        /// 允许吸附的窗口过滤项；为空表示不限制。
        /// 匹配对象：进程名与窗口标题；匹配方式：包含、大小写不敏感。
        /// 写入前归一化：去首尾空白、丢弃空项、忽略大小写去重、
        /// 单项最长 <see cref="AdsorptionFilterDefaults.MaxPatternLength"/> 字符、
        /// 每列表最多 <see cref="AdsorptionFilterDefaults.MaxPatterns"/> 条。
        /// 本进程自身排除不走此列表。
        /// </summary>
        public List<string> AdsorptionWhitelist { get; set; } = new();

        /// <summary>
        /// 禁止吸附的窗口过滤项；默认排除系统窗口与开发工具。
        /// 匹配对象：进程名与窗口标题；匹配方式：包含、大小写不敏感。
        /// 写入前归一化规则同 <see cref="AdsorptionWhitelist"/>。
        /// <para>硬约束：本进程自身的排除由吸附服务直接判定，永不经过设置；
        /// 清空本列表也不会自我吸附。本列表只用于额外排除其他窗口。</para>
        /// </summary>
        public List<string> AdsorptionBlacklist { get; set; } = new(AdsorptionFilterDefaults.Blacklist);

        /// <summary>是否启用超级输入框。默认关闭。</summary>
        public bool SuperInputEnabled { get; set; }

        /// <summary>
        /// 浮窗相对目标窗口底边的偏移。单位与 DIP 等价（逻辑像素）；
        /// 正值向下、负值向上；范围 <see cref="SuperInputLimits.MinBottomOffset"/>
        /// 至 <see cref="SuperInputLimits.MaxBottomOffset"/>，
        /// 步进 <see cref="SuperInputLimits.BottomOffsetStep"/>，默认
        /// <see cref="SuperInputLimits.DefaultBottomOffset"/>。
        /// </summary>
        public int SuperInputBottomOffset { get; set; } = SuperInputLimits.DefaultBottomOffset;

        /// <summary>
        /// 候选条数。范围 <see cref="SuperInputLimits.MinCandidates"/>
        /// 至 <see cref="SuperInputLimits.MaxCandidates"/>，默认
        /// <see cref="SuperInputLimits.DefaultCandidates"/>。
        /// </summary>
        public int SuperInputMaxCandidates { get; set; } = SuperInputLimits.DefaultCandidates;

        /// <summary>
        /// 超级输入浮窗上屏后是否立即发送。
        /// <para>默认 false：发送是不可撤销的外部副作用，未主动开启时绝不自动触发。</para>
        /// <para>仅当文字已成功上屏后才可能触发；上屏失败不得发送。
        /// 该开关不影响浮窗显示与候选检索。</para>
        /// </summary>
        public bool SuperInputAutoSend { get; set; }

        /// <summary>
        /// 目标窗口 → 话术页绑定。默认空集合；旧文件缺少该字段时同样为空。
        /// <para>匹配对象：进程名与窗口标题；方式：包含、大小写不敏感。
        /// 同一 <see cref="WindowScriptBinding.Match"/>（忽略大小写）只保留一条。</para>
        /// <para>多个绑定同时命中时，按 Match 最长优先；长度相同按列表顺序。</para>
        /// </summary>
        public List<WindowScriptBinding> ScriptPageBindings { get; set; } = new();

        /// <summary>
        /// 点击父目录时是否随机发送子目录里的一条话术。默认 false。
        /// <para>false：点击父目录只做展开/收起，不得触发任何发送。</para>
        /// <para>true：才允许从该父目录下随机挑选一条叶子话术并发送。</para>
        /// </summary>
        public bool ScriptRandomSendFromParent { get; set; }

        /// <summary>
        /// 界面语言设置。默认 <see cref="SystemLanguage"/>（跟随系统），
        /// 否则保存 BCP-47 标签（如 zh-CN、en-US）。
        /// </summary>
        public string Language { get; set; } = SystemLanguage;

        /// <summary>保留未知字段，避免旧版本回写时丢失新版本设置。</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extensions { get; set; }
    }

    /// <summary>
    /// 超级输入框设置的取值范围与默认值，供配置层与界面共用。
    /// </summary>
    public static class SuperInputLimits
    {
        /// <summary>候选条数下限。</summary>
        public const int MinCandidates = 3;

        /// <summary>候选条数上限。</summary>
        public const int MaxCandidates = 10;

        /// <summary>候选条数默认值。</summary>
        public const int DefaultCandidates = 5;

        /// <summary>底部偏移下限（DIP，负值向上）。</summary>
        public const int MinBottomOffset = -200;

        /// <summary>底部偏移上限（DIP，正值向下）。</summary>
        public const int MaxBottomOffset = 200;

        /// <summary>底部偏移默认值（DIP）。</summary>
        public const int DefaultBottomOffset = 0;

        /// <summary>底部偏移的界面步进（DIP）。</summary>
        public const int BottomOffsetStep = 10;
    }

    /// <summary>
    /// 吸附过滤的默认值与归一化上限，供配置文档与界面共用。
    /// <para>匹配语义：进程名与窗口标题、包含匹配、大小写不敏感。</para>
    /// <para>本进程自身排除由吸附服务硬判定，不通过黑白名单。</para>
    /// </summary>
    public static class AdsorptionFilterDefaults
    {
        /// <summary>过滤项最大长度（字符）。</summary>
        public const int MaxPatternLength = 128;

        /// <summary>每个列表最大条目数。</summary>
        public const int MaxPatterns = 50;

        public static IReadOnlyList<string> Blacklist { get; } = new[]
        {
            "Explorer.EXE", "System", "Visual", "Debug"
        };
    }
}
