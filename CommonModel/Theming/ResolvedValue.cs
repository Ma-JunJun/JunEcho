namespace CommonModel.Theming
{
    /// <summary>
    /// 解析结果：有效值 + 来源层级。
    /// 用于调试/设置页展示“该值来自哪一层”。
    /// </summary>
    public readonly record struct ResolvedValue<T>(T Value, ThemeLayer Layer);
}
