using System;
using System.Collections.Generic;

namespace CommonModel.Settings
{
    /// <summary>
    /// 通用应用设置（与主题无关）。实现方负责持久化。
    /// </summary>
    public interface IAppSettingsService
    {
        /// <summary>是否启用自动吸附。默认 true；读取失败时也必须保持 true。</summary>
        bool AdsorptionEnabled { get; set; }

        /// <summary>
        /// 允许吸附的窗口过滤项快照；空集合表示不限制。
        /// <para>匹配对象：进程名与窗口标题；匹配方式：包含匹配、大小写不敏感。</para>
        /// <para>写入前归一化：去首尾空白、丢弃空项、忽略大小写去重、单项最长 128 字符、
        /// 每个列表最多 50 条。本列表只用于额外筛选，不参与本进程自身排除。</para>
        /// </summary>
        IReadOnlyList<string> AdsorptionWhitelist { get; }

        /// <summary>
        /// 禁止吸附的窗口过滤项快照。
        /// <para>匹配对象：进程名与窗口标题；匹配方式：包含匹配、大小写不敏感。</para>
        /// <para>写入前归一化：去首尾空白、丢弃空项、忽略大小写去重、单项最长 128 字符、
        /// 每个列表最多 50 条。</para>
        /// <para>硬约束：<b>本进程自身的排除由吸附服务直接判定，永不经过本设置</b>。
        /// 即使清空黑名单，也不会自我吸附；黑名单只用于额外排除其他窗口。</para>
        /// </summary>
        IReadOnlyList<string> AdsorptionBlacklist { get; }

        /// <summary>
        /// 更新吸附过滤项并持久化。null 表示该项不变，空集合表示清空该项。
        /// 写入前按接口属性注释中的规则归一化。
        /// </summary>
        void SetAdsorptionFilters(
            IReadOnlyCollection<string>? whitelist = null,
            IReadOnlyCollection<string>? blacklist = null);

        /// <summary>是否启用超级输入框。默认 false。</summary>
        bool SuperInputEnabled { get; }

        /// <summary>
        /// 浮窗相对目标窗口底边的偏移。单位与 DIP 等价（逻辑像素）；
        /// 正值向下、负值向上；范围 -200..200，步进 10，默认 0。
        /// </summary>
        int SuperInputBottomOffset { get; }

        /// <summary>候选条数。范围 3..10，默认 5。</summary>
        int SuperInputMaxCandidates { get; }

        /// <summary>
        /// 超级输入浮窗上屏后是否立即发送。默认 false。
        /// <para>仅当文字已成功上屏后才可能触发；上屏失败不得发送。
        /// 该开关不影响浮窗显示与候选检索。</para>
        /// <para>发送是不可撤销的外部副作用，未主动开启时绝不自动触发。</para>
        /// </summary>
        bool SuperInputAutoSend { get; }

        /// <summary>
        /// 设置“上屏后立即发送”开关。开关类变更立即落盘，并触发
        /// <see cref="Changed"/>（键为 <see cref="AppSettingsKeys.SuperInputAutoSend"/>）。
        /// </summary>
        void SetSuperInputAutoSend(bool enabled);

        /// <summary>
        /// 目标窗口 → 话术页绑定的快照，按写入顺序返回。
        /// <para>匹配对象：进程名与窗口标题；方式：包含、大小写不敏感。
        /// 同一 Match（忽略大小写）只允许一条绑定。</para>
        /// <para>多个绑定同时命中同一窗口时，按 Match 最长优先；长度相同按列表顺序。
        /// <see cref="WindowScriptBinding.ScriptPageId"/> 为话术页标识，配置层不校验存在性。</para>
        /// </summary>
        IReadOnlyList<WindowScriptBinding> ScriptPageBindings { get; }

        /// <summary>
        /// 新增绑定。归一化后 Match 已存在、参数为空或超出
        /// <see cref="ScriptPageBindingLimits.MaxBindings"/> 时返回 false，不修改。
        /// 成功时延迟合并落盘，并触发 <see cref="AppSettingsKeys.ScriptPageBindings"/> 通知。
        /// </summary>
        bool AddScriptPageBinding(string match, string scriptPageId);

        /// <summary>
        /// 替换已有 Match 对应的话术页标识。Match 不存在或参数无效时返回 false。
        /// 保留原 Match 的大小写与列表位置；页标识相同则返回 true，但不写盘、不发通知。
        /// </summary>
        bool ReplaceScriptPageBinding(string match, string scriptPageId);

        /// <summary>删除指定 Match 的绑定；不存在返回 false。成功时延迟合并落盘并发通知。</summary>
        bool RemoveScriptPageBinding(string match);

        /// <summary>
        /// 点击父目录时是否随机发送子目录里的一条话术。默认 false。
        /// <para>false：点击父目录只做展开/收起，不得触发任何发送。</para>
        /// <para>true：才允许从该父目录下随机挑选一条叶子话术并发送。</para>
        /// </summary>
        bool ScriptRandomSendFromParent { get; }

        /// <summary>
        /// 设置“点击父目录随机发送”开关，变更时立即落盘并触发
        /// <see cref="AppSettingsKeys.ScriptRandomSendFromParent"/> 通知。
        /// </summary>
        /// <returns>值实际发生变化并已受理时返回 true；值未变返回 false。</returns>
        bool SetScriptRandomSendFromParent(bool enabled);

        /// <summary>
        /// 界面语言设置。值为 <see cref="AppSettingsDocument.SystemLanguage"/> 或 BCP-47 标签
        /// （如 zh-CN、en-US）。
        /// </summary>
        string Language { get; }

        /// <summary>
        /// 设置界面语言；非法值归一化为 <see cref="AppSettingsDocument.SystemLanguage"/>。
        /// 变更时立即落盘并触发 <see cref="Changed"/>（键为 <see cref="AppSettingsKeys.Language"/>）。
        /// </summary>
        /// <returns>值实际发生变化并已受理时返回 true；值未变返回 false。</returns>
        bool SetLanguage(string language);

        /// <summary>
        /// 更新超级输入框设置。null 表示该项不变；数值越界自动夹取。
        /// 同一次调用同时改开关与数值时，落盘以“立即保存”为准（见 <see cref="Changed"/>）。
        /// </summary>
        void SetSuperInput(
            bool? enabled = null,
            int? bottomOffset = null,
            int? maxCandidates = null);

        /// <summary>
        /// 任一设置项变更后触发。<see cref="AppSettingsChangedEventArgs.Keys"/> 包含本次全部变更键；
        /// <see cref="AppSettingsChangedEventArgs.Key"/> 仅为首个键，保留给旧订阅方。
        /// <para>落盘策略：开关类（<see cref="AppSettingsKeys.AdsorptionEnabled"/>、
        /// <see cref="AppSettingsKeys.SuperInputEnabled"/>）立即写盘；
        /// 数值/列表类走 400ms 延迟合并写。一次调用同时改开关与数值时，落盘立即执行，
        /// 避免开关状态因延迟而丢失，但 <see cref="AppSettingsChangedEventArgs.Keys"/>
        /// 仍报告全部变更键。</para>
        /// </summary>
        event EventHandler<AppSettingsChangedEventArgs>? Changed;

        /// <summary>立即把当前设置写入磁盘。</summary>
        void Save();

        /// <summary>从磁盘重新读取设置；失败时回落默认值。所有实际变化的键会合并到一次通知中。</summary>
        void Reload();
    }

    /// <summary>
    /// 设置项变更事件参数。支持一次通知携带多个键。
    /// </summary>
    public sealed class AppSettingsChangedEventArgs : EventArgs
    {
        /// <summary>单键通知（兼容旧调用方）。</summary>
        public AppSettingsChangedEventArgs(string key)
            : this(new[] { key })
        {
        }

        /// <summary>多键通知。</summary>
        public AppSettingsChangedEventArgs(IReadOnlyList<string> keys)
        {
            ArgumentNullException.ThrowIfNull(keys);
            if (keys.Count == 0)
            {
                throw new ArgumentException("至少需要一个变更键。", nameof(keys));
            }

            var copy = new string[keys.Count];
            for (var i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                if (string.IsNullOrWhiteSpace(key))
                {
                    throw new ArgumentException("变更键不能为空。", nameof(keys));
                }

                copy[i] = key;
            }

            Keys = copy;
            Key = copy[0];
        }

        /// <summary>本次通知的首个变更键；旧订阅方兼容用。</summary>
        public string Key { get; }

        /// <summary>本次通知包含的全部变更键，顺序与检出顺序一致；至少一个。</summary>
        public IReadOnlyList<string> Keys { get; }
    }

    /// <summary>
    /// 设置键名常量，供事件订阅方与上层调用方使用。
    /// </summary>
    public static class AppSettingsKeys
    {
        /// <summary>自动吸附开关。</summary>
        public const string AdsorptionEnabled = "adsorptionEnabled";

        /// <summary>吸附黑白名单（作为一组变更）。</summary>
        public const string AdsorptionFilters = "adsorptionFilters";

        /// <summary>超级输入框开关。</summary>
        public const string SuperInputEnabled = "superInputEnabled";

        /// <summary>超级输入框底部偏移（DIP）。</summary>
        public const string SuperInputBottomOffset = "superInputBottomOffset";

        /// <summary>超级输入框候选条数。</summary>
        public const string SuperInputMaxCandidates = "superInputMaxCandidates";

        /// <summary>超级输入浮窗上屏后是否立即发送。</summary>
        public const string SuperInputAutoSend = "superInputAutoSend";

        /// <summary>目标窗口 → 话术页绑定（作为一组变更）。</summary>
        public const string ScriptPageBindings = "scriptPageBindings";

        /// <summary>点击父目录时是否随机发送子目录话术。</summary>
        public const string ScriptRandomSendFromParent = "scriptRandomSendFromParent";

        /// <summary>界面语言（system 或 BCP-47 标签）。</summary>
        public const string Language = "language";
    }
}
