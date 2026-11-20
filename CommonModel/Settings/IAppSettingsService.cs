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

        /// <summary>允许吸附的窗口过滤项快照；空集合表示不限制。</summary>
        IReadOnlyList<string> AdsorptionWhitelist { get; }

        /// <summary>禁止吸附的窗口过滤项快照。</summary>
        IReadOnlyList<string> AdsorptionBlacklist { get; }

        /// <summary>
        /// 更新吸附过滤项并持久化。null 表示该项不变，空集合表示清空该项。
        /// </summary>
        void SetAdsorptionFilters(
            IReadOnlyCollection<string>? whitelist = null,
            IReadOnlyCollection<string>? blacklist = null);

        /// <summary>任一设置项变更后触发，参数包含改动的键名。</summary>
        event EventHandler<AppSettingsChangedEventArgs>? Changed;

        /// <summary>立即把当前设置写入磁盘。</summary>
        void Save();

        /// <summary>从磁盘重新读取设置；失败时回落默认值。</summary>
        void Reload();
    }

    /// <summary>
    /// 设置项变更事件参数。
    /// </summary>
    public sealed class AppSettingsChangedEventArgs : EventArgs
    {
        public AppSettingsChangedEventArgs(string key) => Key = key;

        /// <summary>改动的键名，取值见 <see cref="AppSettingsKeys"/>。</summary>
        public string Key { get; }
    }

    /// <summary>
    /// 设置键名常量，供事件订阅方与上层调用方使用。
    /// </summary>
    public static class AppSettingsKeys
    {
        public const string AdsorptionEnabled = "adsorptionEnabled";
        public const string AdsorptionFilters = "adsorptionFilters";
    }
}
