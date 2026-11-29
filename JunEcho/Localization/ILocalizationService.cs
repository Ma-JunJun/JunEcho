using System.Collections.Generic;

namespace JunEcho.Localization
{
    /// <summary>设置页可选择的语言项。<see cref="Value"/> 为 "system" 或 BCP-47 标签。</summary>
    public sealed record LanguageChoice(string Value, string DisplayName);

    /// <summary>
    /// 界面语言解析与文案读取。
    /// <para>
    /// 静态文案在主机制上走 .resw + x:Uid；本服务负责启动期语言覆盖、系统语言匹配，
    /// 以及代码内文案的 <see cref="Get"/> / <see cref="Format"/>。
    /// </para>
    /// <para>运行时切换语言不在本阶段支持：语言设置保存后需重启应用生效。</para>
    /// </summary>
    public interface ILocalizationService
    {
        /// <summary>当前生效的 BCP-47 语言标签（例如 zh-CN、en-US）。</summary>
        string CurrentLanguage { get; }

        /// <summary>设置页可选择的语言项；显示名按当前生效语言解析。</summary>
        IReadOnlyList<LanguageChoice> LanguageChoices { get; }

        /// <summary>
        /// 读取持久化语言设置、计算生效语言并设置 <c>PrimaryLanguageOverride</c>。
        /// 必须在创建任何页面/窗口 XAML 之前调用。
        /// </summary>
        void ApplyStartupLanguage();

        /// <summary>读取一条资源；缺失时返回 key 本身，便于暴露未翻译项。</summary>
        string Get(string key);

        /// <summary>读取一条带占位符的资源并格式化；缺失时返回 key 本身。</summary>
        string Format(string key, params object[] args);
    }
}
