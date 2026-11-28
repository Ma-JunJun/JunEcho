using CommonModel.Common.Enums;
using CommonModel.Common.Navigation;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Threading.Tasks;

namespace JunEcho.Services
{
    /// <summary>
    /// Decouples page-type resolution from View code-behind.
    /// <para>导航按 Frame 串行：同一 Frame 的两次导航不会并发建页。</para>
    /// </summary>
    public interface INavigationService
    {
        /// <summary>Navigate the given Frame to the page matching the tag name.</summary>
        Task<PageNavigationResult> NavigateTo(Frame frame, string tagName);

        /// <summary>Navigate the given Frame to the page matching the PageTag enum value.</summary>
        Task<PageNavigationResult> NavigateTo(Frame frame, PageTag pageTag);

        /// <summary>询问当前 Frame 内容是否允许离开；未实现守卫的页面直接放行。</summary>
        Task<bool> RequestLeaveAsync(Frame frame);

        /// <summary>关停全部 Frame 的导航器并清空缓存；窗口真正关闭前调用。</summary>
        Task ShutdownAsync();

        /// <summary>Get the page Type for a tag name. Returns null when unknown.</summary>
        Type? GetPageType(string tagName);
    }
}
