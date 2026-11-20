namespace CommonModel.Settings
{
    /// <summary>
    /// 目标窗口 → 话术页的绑定。
    /// <para><see cref="Match"/> 是对目标进程名或窗口标题的包含匹配文字，大小写不敏感。</para>
    /// <para>多个绑定同时命中同一窗口时，消费者应按 <see cref="Match"/> 最长优先；
    /// 长度相同则按绑定在列表中的先后顺序。</para>
    /// <para><see cref="ScriptPageId"/> 沿用话术页标识（ScriptTitle.PId）；配置层不校验其是否存在。</para>
    /// </summary>
    public sealed record WindowScriptBinding(string Match, string ScriptPageId);

    /// <summary>
    /// 窗口-话术页绑定的归一化与容量上限。
    /// </summary>
    public static class ScriptPageBindingLimits
    {
        /// <summary>匹配文字最大长度（字符）。</summary>
        public const int MaxMatchLength = 128;

        /// <summary>绑定条数上限。</summary>
        public const int MaxBindings = 50;
    }
}
