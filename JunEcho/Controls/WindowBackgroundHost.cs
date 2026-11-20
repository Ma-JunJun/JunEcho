using Microsoft.UI.Xaml.Controls;

namespace JunEcho.Controls
{
    /// <summary>
    /// 窗口背景宿主：位于窗口内容最底层，承载皮肤背景、圆角与边框，页面内容叠加其上。
    /// 默认外观由 Styles/Themes/WindowSkinStyle.xaml 独立提供，不与其它样式字典合并。
    /// 圆角使用 <see cref="Control.CornerRadius"/>，由窗口级皮肤设置写入。
    /// </summary>
    public sealed class WindowBackgroundHost : ContentControl
    {
        public WindowBackgroundHost()
        {
            DefaultStyleKey = typeof(WindowBackgroundHost);
        }
    }
}
