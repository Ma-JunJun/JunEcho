using System.Collections.Generic;

namespace CommonModel.Theming
{
    /// <summary>
    /// 主题配置加载结果中与"是否发生回退/部分恢复"有关的事实，供上层提示用户。
    /// </summary>
    public sealed class ThemeLoadReport
    {
        private readonly List<string> _errors = new();
        private readonly List<string> _warnings = new();

        /// <summary>是否因配置不可用而整体回退到内置默认文档。</summary>
        public bool FellBackToDefaults { get; internal set; }

        /// <summary>是否只恢复了部分字段/皮肤（其余内容无法解析）。</summary>
        public bool PartiallyRecovered { get; internal set; }

        /// <summary>原文件是否已改名备份为 .bak。</summary>
        public bool CorruptFileBackedUp { get; internal set; }

        /// <summary>备份文件路径；未备份时为 null。</summary>
        public string? BackupFilePath { get; internal set; }

        /// <summary>实际读到的 schemaVersion；未读到时为 null。</summary>
        public int? SchemaVersion { get; internal set; }

        /// <summary>导致回退或跳过的错误。</summary>
        public IReadOnlyList<string> Errors => _errors;

        /// <summary>不阻断加载、但值得提示的告警（例如版本不匹配）。</summary>
        public IReadOnlyList<string> Warnings => _warnings;

        /// <summary>是否存在任何回退、备份或告警。</summary>
        public bool HasProblems => FellBackToDefaults || PartiallyRecovered || CorruptFileBackedUp ||
                                   _errors.Count > 0 || _warnings.Count > 0;

        internal void AddError(string message) => _errors.Add(message);

        /// <summary>记录一条不阻断加载的告警（含加载期兼容归并说明）。</summary>
        public void AddWarning(string message) => _warnings.Add(message);
    }

    /// <summary>
    /// 可选的存储诊断契约：需要感知"配置是否发生回退/部分恢复"的调用方使用。
    /// </summary>
    public interface IThemeSettingsStoreDiagnostics
    {
        /// <summary>最近一次 <see cref="IThemeSettingsStore.Load"/> 的结果。</summary>
        ThemeLoadReport LastLoadReport { get; }
    }
}
