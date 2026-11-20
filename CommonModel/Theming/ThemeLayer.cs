namespace CommonModel.Theming
{
    /// <summary>
    /// 主题层级。数值越大优先级越高。
    /// 解析顺序固定为 Global → Window → Region/Page → Control，
    /// 子层中为 null 的属性表示“继承父层”。
    /// </summary>
    public enum ThemeLayer
    {
        /// <summary>全局层（整窗、所有页面/控件的默认值）。</summary>
        Global = 0,

        /// <summary>窗口层（窗口背景、透明度、圆角等）。</summary>
        Window = 1,

        /// <summary>区域/页面层（导航栏、内容区、具体页面）。</summary>
        Region = 2,

        /// <summary>控件层（按控件类型或控件实例覆盖）。</summary>
        Control = 3
    }
}
