namespace CommonModel.Theming
{
    /// <summary>
    /// 自定义背景图仓库：负责把用户选择的图片复制到 ThemeBackgrounds 目录并生成稳定路径。
    /// </summary>
    public interface IThemeBackgroundLibrary
    {
        /// <summary>导入一张背景图，返回复制后的绝对路径。</summary>
        string Import(string sourceFilePath);

        /// <summary>列出已导入的背景图绝对路径。</summary>
        IReadOnlyList<string> List();

        /// <summary>删除指定背景图。</summary>
        bool Delete(string filePath);
    }
}
