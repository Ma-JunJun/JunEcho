namespace CommonModel.Theming
{
    /// <summary>
    /// 皮肤配置持久化入口。默认实现见 <see cref="JsonThemeSettingsStore"/>；
    /// 配置层可提供自己的实现（同名接口），主程序通过 DI 注入。
    /// </summary>
    public interface IThemeSettingsStore
    {
        /// <summary>读取皮肤文档；文件不存在或损坏时返回内置默认文档。</summary>
        ThemeProfileDocument Load();

        /// <summary>保存皮肤文档（原子写入）。</summary>
        void Save(ThemeProfileDocument document);

        /// <summary>清除已保存的皮肤配置。</summary>
        void Reset();
    }
}
