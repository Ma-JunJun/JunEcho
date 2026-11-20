using System;

using CommonModel.Theming;

namespace JunEcho.Theming
{
    /// <summary>
    /// 主题引擎（主程序单例）。只负责 token 解析、当前皮肤、变更通知与窗口外观应用；
    /// 不承载任何具体控件的 Style，控件外观仍由 JunEcho/Styles 下各样式文件负责。
    /// </summary>
    public interface IThemeService
    {
        /// <summary>全部命名皮肤。</summary>
        ThemeProfileDocument Document { get; }

        /// <summary>当前生效皮肤（预览时可能未保存）。</summary>
        ThemeProfile ActiveProfile { get; }

        /// <summary>主题发生变化（预览、提交、切换、恢复默认）。UI 线程触发。</summary>
        event EventHandler? ThemeChanged;

        /// <summary>从持久化读取皮肤；应用启动时调用一次。</summary>
        void Load();

        /// <summary>实时预览一套皮肤（不落盘）。</summary>
        void Preview(ThemeProfile profile);

        /// <summary>提交一套皮肤：设为活动皮肤并保存。</summary>
        void Commit(ThemeProfile profile);

        /// <summary>切换到指定已保存皮肤并保存。</summary>
        void SelectProfile(string profileId);

        /// <summary>
        /// 删除一套皮肤并保存。删除的是当前皮肤时自动切到 dark（不存在则第一套/新建默认）。
        /// 返回是否删除成功（Id 不存在返回 false）。
        /// </summary>
        bool DeleteProfile(string profileId);

        /// <summary>
        /// 导出一套皮肤为 JSON 文件，返回实际写入的路径。
        /// 复用 <see cref="IThemeProfileExchange"/>，不在此处另写序列化。
        /// 皮肤不存在时抛出 <see cref="ArgumentException"/>。
        /// </summary>
        string ExportProfile(string profileId, string targetFilePath);

        /// <summary>
        /// 从 JSON 文件导入一套皮肤：补齐作用域条目、加入文档并设为当前皮肤、保存，返回导入的皮肤。
        /// </summary>
        ThemeProfile ImportProfile(string sourceFilePath);

        /// <summary>恢复内置默认皮肤并保存。</summary>
        void RestoreDefaults();

        /// <summary>按作用域解析有效样式。</summary>
        ResolvedThemeStyle Resolve(string? regionKey = null, string? controlKey = null, string? controlTypeKey = null);

        /// <summary>解析窗口层样式。</summary>
        ResolvedWindowStyle ResolveWindow();
    }
}
