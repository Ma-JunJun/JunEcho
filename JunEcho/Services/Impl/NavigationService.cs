using CommonModel.Common.Enums;
using CommonModel.Common.Navigation;

using JunEcho.Localization;
using JunEcho.Navigation;
using JunEcho.Services;

using Microsoft.Extensions.DependencyInjection;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 按 <see cref="PageCatalog"/> 解析页面类型，并按 Frame 缓存导航器与内容宿主。
    /// <para>页面元数据只在登记表里维护；页面实例由 <see cref="PageFactory"/> 创建。</para>
    /// </summary>
    public sealed class NavigationService : INavigationService
    {
        // 延迟注入：导航服务在启动期就被外壳构造，不能因此提前创建通知窗口。
        private readonly Lazy<INotificationService>? _notifications;
        private readonly PageFactory _pageFactory;
        private readonly ILocalizationService _localization;
        private readonly Dictionary<Frame, FrameEntry> _frames = new();
        private int _shutdown;

        public NavigationService(
            IServiceProvider services,
            IServiceProviderIsService serviceProbe,
            ILocalizationService localization,
            Lazy<INotificationService>? notifications = null)
        {
            ArgumentNullException.ThrowIfNull(services);

            _pageFactory = new PageFactory(services, serviceProbe);
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
            _notifications = notifications;
        }

        public async Task<PageNavigationResult> NavigateTo(Frame frame, string tagName)
            => await NavigateCoreAsync(frame, tagName);

        public async Task<PageNavigationResult> NavigateTo(Frame frame, PageTag pageTag)
            => await NavigateCoreAsync(frame, PageIds.Get(pageTag));

        public Type? GetPageType(string tagName)
            => PageCatalog.TryGet(tagName, out var page) ? page.PageType : null;

        /// <summary>询问当前 Frame 内容是否允许离开；页面无法弹窗时消费一次性强制放行。</summary>
        public async Task<bool> RequestLeaveAsync(Frame frame)
        {
            ArgumentNullException.ThrowIfNull(frame);

            if (frame.Content is not IFrameLeaveGuard guard)
            {
                return true;
            }

            var allowed = await guard.TryLeaveAsync();
            return allowed || guard.TryTakeForceLeave();
        }

        /// <summary>关停全部 Frame 的导航器并清空缓存；重复调用无副作用。</summary>
        public async Task ShutdownAsync()
        {
            Interlocked.Exchange(ref _shutdown, 1);

            var entries = _frames.Values.ToArray();
            foreach (var entry in entries)
            {
                await entry.Navigator.ShutdownAsync();
            }

            _frames.Clear();
        }

        private async Task<PageNavigationResult> NavigateCoreAsync(Frame frame, string? routeId)
        {
            ArgumentNullException.ThrowIfNull(frame);

            if (Volatile.Read(ref _shutdown) != 0)
            {
                return PageNavigationResult.Cancelled;
            }

            if (!PageCatalog.TryGet(routeId, out var page))
            {
                ReportMissing(routeId);
                // 未登记路由视作本次导航取消：不建页，调用方负责回退选择项。
                return PageNavigationResult.Cancelled;
            }

            var entry = GetOrCreateEntry(frame);
            if (Volatile.Read(ref _shutdown) != 0)
            {
                return PageNavigationResult.Cancelled;
            }

            return await entry.Navigator.NavigateAsync(
                entry.Host,
                page.PageType,
                page.ViewModelType,
                _ => RequestLeaveAsync(frame));
        }

        private FrameEntry GetOrCreateEntry(Frame frame)
        {
            if (_frames.TryGetValue(frame, out var existing))
            {
                return existing;
            }

            var entry = new FrameEntry(
                new PageNavigator(
                    _pageFactory.Create,
                    createFailed: ReportCreateFailed,
                    contentFailed: ReportContentFailed,
                    detachFailed: ReportDetachFailed),
                new FrameContentHost(frame));

            _frames[frame] = entry;
            TrySeed(entry, frame);
            return entry;
        }

        /// <summary>
        /// 外壳首次装填或外部直接塞入页面时，把已有内容纳入追踪；只在导航器尚无当前页时尝试。
        /// </summary>
        private void TrySeed(FrameEntry entry, Frame frame)
        {
            if (!entry.Navigator.CanSeed || frame.Content is not IPageViewModelHost page)
            {
                return;
            }

            try
            {
                entry.Navigator.Seed(page, page.ViewModel);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[navigation] 接管已有页面失败：{ex.Message}");
                _notifications?.Value.Show(new NoticeRequest(
                    NoticeLevel.Warning,
                    _localization.Get("Navigation_SeedFailed"),
                    DedupeKey: "navigation.page.seed.failed"));
            }
        }

        private void ReportCreateFailed(Type pageType, Exception ex)
        {
            Debug.WriteLine($"[navigation] 页面创建失败 {pageType.Name}：{ex.Message}");
            _notifications?.Value.Show(new NoticeRequest(
                NoticeLevel.Warning,
                _localization.Format("Navigation_CreateFailed", pageType.Name),
                DedupeKey: "navigation.page.create.failed"));
        }

        private void ReportContentFailed(Type pageType, Exception ex)
        {
            Debug.WriteLine($"[navigation] 页面切换失败 {pageType.Name}：{ex.Message}");
            _notifications?.Value.Show(new NoticeRequest(
                NoticeLevel.Warning,
                _localization.Format("Navigation_ContentFailed", pageType.Name),
                DedupeKey: "navigation.page.content.failed"));
        }

        private void ReportDetachFailed(Type pageType, Exception ex)
        {
            Debug.WriteLine($"[navigation] 页面退订失败 {pageType.Name}：{ex.Message}");
        }

        /// <summary>
        /// 目标页面未登记：不导航、不猜测，留下可查记录并给用户一条警告。
        /// </summary>
        private void ReportMissing(string? routeId)
        {
            var route = string.IsNullOrWhiteSpace(routeId) ? null : routeId.Trim();
            Debug.WriteLine($"[navigation] 未登记的页面路由: {route ?? "(空)"}");

            var shown = route ?? _localization.Get("Navigation_EmptyRoute");
            _notifications?.Value.Show(new NoticeRequest(
                NoticeLevel.Warning,
                _localization.Format("Navigation_PageMissing", shown),
                DedupeKey: "navigation.page.missing"));
        }

        private sealed class FrameEntry
        {
            public FrameEntry(PageNavigator navigator, FrameContentHost host)
            {
                Navigator = navigator;
                Host = host;
            }

            public PageNavigator Navigator { get; }

            public FrameContentHost Host { get; }
        }
    }
}
