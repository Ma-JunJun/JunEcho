using System;
using System.Threading;
using System.Threading.Tasks;

namespace CommonModel.Common.Navigation
{
    /// <summary>一次导航的结局。</summary>
    public enum PageNavigationResult
    {
        /// <summary>换页成功（无论旧页/旧 VM 的退订是否抛异常）。</summary>
        Succeeded = 0,

        /// <summary>当前页的离开守卫拒绝，未创建新页。</summary>
        GuardDenied = 1,

        /// <summary>
        /// 新页创建失败，内容保持原样，旧页与旧 VM 均未退订。
        /// <para>工厂在抛出前必须自行对已解析的 ViewModel 调用 <see cref="IDetachable.Detach"/>；
        /// 编排层只拿到异常，无法感知那个实例。</para>
        /// </summary>
        CreateFailed = 2,

        /// <summary>内容替换失败，已尝试恢复旧内容，并退订新页与新 VM。</summary>
        /// <remarks>
        /// 回滚是把旧页**同一个实例**重新挂回宿主；旧页不会经过 Detach，
        /// 因此页面不得把 Unloaded 当作可逆清理点，也不得在 Unloaded 里销毁数据。
        /// </remarks>
        ContentFailed = 3,

        /// <summary>导航期间窗口已关停：不写回当前页，已创建的新页与新 VM 会立即回收。</summary>
        Cancelled = 4,

        /// <summary>已有一次导航在执行：本次请求不排队、不建页，由调用方回退选择项。</summary>
        Busy = 5,
    }

    /// <summary>
    /// 页面导航编排（不含任何 UI 类型）：守卫 → 建新页 → 替换内容 → 退订旧页与旧 VM。
    /// <para>并发调用不排队：已有导航执行时再次请求直接返回 <see cref="PageNavigationResult.Busy"/>，
    /// 所有 await 都不切换同步上下文，续体留在调用方的 UI 上下文。</para>
    /// <para><b>线程约定</b>：<see cref="NavigateAsync"/>、<see cref="Seed"/>、<see cref="Shutdown"/>、
    /// <see cref="ShutdownAsync"/> 必须在同一个 UI 线程调用。</para>
    /// <para><b>重入约定</b>：<see cref="IContentHost.Content"/> 的 setter 不得重入导航或关停
    /// （不要在 setter 里再次调用本类的方法）。</para>
    /// <para>退订边界：页级 <see cref="IDetachable"/> 只释放页面自有资源（视图事件、计时器等），
    /// 不碰 ViewModel；声明式主题作用域由 ThemeScope 管理；ViewModel 的退订由本类单独调用。</para>
    /// <para>失败时保持旧页可用；退订失败不影响换页结论。</para>
    /// </summary>
    public sealed class PageNavigator
    {
        private readonly Func<Type, Type, object> _createPage;
        private readonly Action<Type, Exception>? _createFailed;
        private readonly Action<Type, Exception>? _contentFailed;
        private readonly Action<Type, Exception>? _detachFailed;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private int _shutdown;

        /// <param name="createPage">
        /// 按 (页面类型, ViewModel 类型) 创建页面实例；失败直接抛。
        /// 抛出前必须自行退订已解析的 ViewModel（见 <see cref="PageNavigationResult.CreateFailed"/>）。
        /// </param>
        /// <param name="createFailed">建页失败回调，参数为页面类型。</param>
        /// <param name="contentFailed">内容替换失败回调，参数为页面类型。</param>
        /// <param name="detachFailed">退订抛异常时的回调，参数为**被退订对象的页面类型**；不影响换页结果。</param>
        public PageNavigator(
            Func<Type, Type, object> createPage,
            Action<Type, Exception>? createFailed = null,
            Action<Type, Exception>? contentFailed = null,
            Action<Type, Exception>? detachFailed = null)
        {
            _createPage = createPage ?? throw new ArgumentNullException(nameof(createPage));
            _createFailed = createFailed;
            _contentFailed = contentFailed;
            _detachFailed = detachFailed;
        }

        /// <summary>当前页面实例；由导航层持有，不从宿主回读。</summary>
        public object? CurrentPage { get; private set; }

        /// <summary>当前页面类型；未接管页面时为 null。</summary>
        public Type? CurrentPageType { get; private set; }

        /// <summary>当前页面的 ViewModel；由导航层持有，不从宿主回读。</summary>
        public object? CurrentViewModel { get; private set; }

        /// <summary>当前没有接管页面且未关停时，才允许把宿主里已有的页面纳入追踪。</summary>
        public bool CanSeed => CurrentPage is null && Volatile.Read(ref _shutdown) == 0;

        /// <summary>
        /// 接管一个外部直接塞入宿主的页面（例如外壳首次装填），使其同样纳入追踪与退订。
        /// 已有当前页时先退订它，再接管新页。必须在 UI 线程调用；关停后调用会抛异常。
        /// </summary>
        public void Seed(object page, object? viewModel)
        {
            ArgumentNullException.ThrowIfNull(page);

            if (page is not IPageViewModelHost)
            {
                throw new ArgumentException(
                    $"页面类型 {page.GetType().Name} 必须实现 {nameof(IPageViewModelHost)}。",
                    nameof(page));
            }

            if (Volatile.Read(ref _shutdown) != 0)
            {
                throw new InvalidOperationException("导航已关停，不能再接管页面。");
            }

            var previousPage = CurrentPage;
            var previousPageType = CurrentPageType;
            var previousViewModel = CurrentViewModel;

            CurrentPage = page;
            CurrentPageType = page.GetType();
            CurrentViewModel = viewModel;

            TryDetach(previousPage, previousPageType);
            TryDetach(previousViewModel, previousPageType);
        }

        /// <summary>窗口关闭时清空追踪并退订当前页与当前 VM；重复调用无副作用。必须在 UI 线程调用。</summary>
        /// <remarks>生产路径统一走 <see cref="ShutdownAsync"/>；同步入口只保留给同程序集/测试使用。</remarks>
        internal void Shutdown()
        {
            ShutdownCore();
        }

        /// <summary>
        /// 等待在途导航结束后再关停，保证“建页中关窗”不会留下页面与 VM；重复调用无副作用。
        /// 必须在 UI 线程调用。
        /// </summary>
        public async Task ShutdownAsync()
        {
            // 先置关停标记再排队：在途导航在守卫/建页之后会看到关停并返回 Cancelled，
            // 不会把页面写回正在关闭的宿主；随后再等待它释放串行门并清理。
            Interlocked.Exchange(ref _shutdown, 1);

            await _gate.WaitAsync();
            try
            {
                ShutdownCore();
            }
            finally
            {
                _gate.Release();
            }
        }

        private void ShutdownCore()
        {
            Interlocked.Exchange(ref _shutdown, 1);

            var page = CurrentPage;
            var pageType = CurrentPageType;
            var viewModel = CurrentViewModel;

            CurrentPage = null;
            CurrentPageType = null;
            CurrentViewModel = null;

            TryDetach(page, pageType);
            TryDetach(viewModel, pageType);
        }

        /// <summary>
        /// 执行一次导航。
        /// </summary>
        /// <param name="host">承载内容的宿主。</param>
        /// <param name="pageType">目标页面类型。</param>
        /// <param name="viewModelType">目标 ViewModel 类型。</param>
        /// <param name="canLeave">离开守卫；参数为当前页（首次为 null），返回 false 表示拒绝。</param>
        public async Task<PageNavigationResult> NavigateAsync(
            IContentHost host,
            Type pageType,
            Type viewModelType,
            Func<object?, Task<bool>>? canLeave = null)
        {
            ArgumentNullException.ThrowIfNull(host);
            ArgumentNullException.ThrowIfNull(pageType);
            ArgumentNullException.ThrowIfNull(viewModelType);

            // 同一时刻只允许一次换页；正在导航时直接返回 Busy，不排队。
            // 这里刻意不 ConfigureAwait(false)，续体留在调用方上下文。
            if (!await _gate.WaitAsync(0))
            {
                return PageNavigationResult.Busy;
            }

            try
            {
                if (Volatile.Read(ref _shutdown) != 0)
                {
                    return PageNavigationResult.Cancelled;
                }

                if (canLeave is not null && !await canLeave(CurrentPage))
                {
                    return PageNavigationResult.GuardDenied;
                }

                if (Volatile.Read(ref _shutdown) != 0)
                {
                    return PageNavigationResult.Cancelled;
                }

                object page;
                try
                {
                    page = _createPage(pageType, viewModelType)
                        ?? throw new InvalidOperationException($"页面工厂为 {pageType.Name} 返回了 null。");
                }
                catch (Exception ex)
                {
                    _createFailed?.Invoke(pageType, ex);
                    return PageNavigationResult.CreateFailed;
                }

                var nextViewModel = (page as IPageViewModelHost)?.ViewModel;

                // 建页期间窗口可能已关停：新页与新 VM 都不能留，更不能写回当前页。
                if (Volatile.Read(ref _shutdown) != 0)
                {
                    TryDetach(page, pageType);
                    TryDetach(nextViewModel, pageType);
                    return PageNavigationResult.Cancelled;
                }

                var previousPage = CurrentPage;
                var previousPageType = CurrentPageType;
                var previousViewModel = CurrentViewModel;

                try
                {
                    host.Content = page;
                }
                catch (Exception ex)
                {
                    // 恢复旧内容；恢复本身失败也不能掩盖原始错误。
                    try
                    {
                        host.Content = previousPage;
                    }
                    catch
                    {
                    }

                    // 新页已建好但没上屏：页面级资源与 VM 都要回收。
                    TryDetach(page, pageType);
                    TryDetach(nextViewModel, pageType);
                    _contentFailed?.Invoke(pageType, ex);
                    return PageNavigationResult.ContentFailed;
                }

                // 换页已完成：旧页（页级资源）与旧 VM（订阅）分别退订，失败只上报。
                TryDetach(previousPage, previousPageType);
                TryDetach(previousViewModel, previousPageType);

                CurrentPage = page;
                CurrentPageType = pageType;
                CurrentViewModel = nextViewModel;
                return PageNavigationResult.Succeeded;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// 退订页面或 VM。类型用于上报，优先取被退订对象自己的页面类型，
        /// 取不到才退回当前页类型，保证回调里看到的是“旧页类型”。
        /// </summary>
        private void TryDetach(object? target, Type? pageType)
        {
            if (target is not IDetachable detachable)
            {
                return;
            }

            try
            {
                detachable.Detach();
            }
            catch (Exception ex)
            {
                _detachFailed?.Invoke(pageType ?? CurrentPageType ?? typeof(object), ex);
            }
        }
    }
}
