namespace CommonModel.Settings
{
    /// <summary>
    /// 应用设置存储的可选诊断能力。不改变 <see cref="IAppSettingsService"/> 现有契约，
    /// 消费方按需将实例转换到本接口读取诊断信息。
    /// </summary>
    public interface IAppSettingsDiagnostics
    {
        /// <summary>
        /// 最近一次因配置文件不可读而改名备份的完整路径；
        /// 未发生过备份时为 <c>null</c>。
        /// </summary>
        string? LastBackupFilePath { get; }
    }
}
