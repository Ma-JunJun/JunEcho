namespace CommonModel.Theming
{
    /// <summary>皮肤导入/导出入口（由配置层实现，主程序通过 DI 使用）。</summary>
    public interface IThemeProfileExchange
    {
        /// <summary>把一套皮肤导出为 JSON 文件。</summary>
        void Export(ThemeProfile profile, string destinationFile);

        /// <summary>从 JSON 文件导入一套皮肤。</summary>
        ThemeProfile Import(string sourceFile);
    }
}
