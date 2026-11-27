using CommonModel.Common.Enums;

using JunEcho.Navigation;
using JunEcho.Services;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Diagnostics;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 按 <see cref="PageCatalog"/> 解析页面类型；页面元数据只在登记表里维护。
    /// </summary>
    public sealed class NavigationService : INavigationService
    {
        // 延迟注入：导航服务在启动期就被外壳构造，不能因此提前创建通知窗口。
        private readonly Lazy<INotificationService>? _notifications;

        public NavigationService(Lazy<INotificationService>? notifications = null)
        {
            _notifications = notifications;
        }

        public void NavigateTo(Frame frame, string tagName)
        {
            if (!PageCatalog.TryGet(tagName, out var page))
            {
                ReportMissing(tagName);
                return;
            }

            frame.Navigate(page.PageType);
        }

        public void NavigateTo(Frame frame, PageTag pageTag)
        {
            if (!PageCatalog.TryGet(PageIds.Get(pageTag), out var page))
            {
                ReportMissing(PageIds.Get(pageTag));
                return;
            }

            frame.Navigate(page.PageType);
        }

        public Type? GetPageType(string tagName)
            => PageCatalog.TryGet(tagName, out var page) ? page.PageType : null;

        /// <summary>
        /// 目标页面未登记：不导航、不猜测，留下可查记录并给用户一条警告。
        /// </summary>
        private void ReportMissing(string? routeId)
        {
            var shown = string.IsNullOrWhiteSpace(routeId) ? "(空)" : routeId.Trim();
            Debug.WriteLine($"[navigation] 未登记的页面路由: {shown}");

            _notifications?.Value.Show(new NoticeRequest(
                NoticeLevel.Warning,
                $"目标页面不存在（{shown}），未执行跳转。",
                DedupeKey: "navigation.page.missing"));
        }
    }
}
