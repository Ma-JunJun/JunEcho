using System;
using System.Threading.Tasks;

using Microsoft.UI.Xaml.Controls;

namespace JunEcho.Theming
{
    /// <summary>
    /// 弹层主题辅助。ContentDialog 打开后其内容位于独立 Popup 根，
    /// 需要在 ShowAsync 之后下一帧补一次作用域下发。
    /// </summary>
    public static class ThemeDialogExtensions
    {
        /// <summary>
        /// 打开对话框并在其弹出后补刷主题。
        /// </summary>
        public static async Task<ContentDialogResult> ShowThemedAsync(this ContentDialog dialog, ThemeScopeHost? scope)
        {
            ArgumentNullException.ThrowIfNull(dialog);

            var operation = dialog.ShowAsync();
            scope?.ApplyPopupsDeferred();
            return await operation;
        }
    }
}
