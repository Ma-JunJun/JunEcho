using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using CommonModel.Common.Navigation;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 页面导航契约（公共层纯逻辑）护栏：退订幂等、登记校验、导航编排的全部路径
    /// （守卫、建页失败、成功顺序、内容失败、退订抛异常、并发、接管与关停、异步上下文）。
    /// </summary>
    internal static class NavigationContractTests
    {
        internal static void Register(TestRunner runner)
        {
            runner
                .Add("nav.detach", "Detach 只执行一次，第二次无副作用", DetachIsIdempotent);
            runner
                .Add("nav.rules", "合规页面没有违规项", RulesAcceptValidRegistration)
                .Add("nav.rules", "各类违规都能被指出", RulesReportViolations);
            runner
                .Add("nav.navigate", "守卫拒绝时不建页、不换内容", GuardDeniedKeepsContent)
                .Add("nav.navigate", "建页失败时不换内容、不退订旧页与旧 VM", CreateFailedKeepsContent)
                .Add("nav.navigate", "成功时顺序为 建页 → 设置内容 → 退订旧页 → 退订旧 VM", SuccessOrdersCreateSetThenDetach)
                .Add("nav.navigate", "内容替换失败时恢复旧内容并退订新页与新 VM", ContentFailedRestoresAndDetachesNew)
                .Add("nav.navigate", "退订抛异常不影响换页结论，上报旧页类型", DetachThrowDoesNotAffectResult)
                .Add("nav.navigate", "工厂返回 null 视为建页失败", NullPageIsCreateFailed)
                .Add("nav.navigate", "守卫续体留在原同步上下文", GuardContinuationKeepsContext)
                .Add("nav.navigate", "并发导航第二次立即返回 Busy，旧 VM 只退订一次", ConcurrentNavigationsReturnBusy)
                .Add("nav.navigate", "守卫挂起时关停：不建页、不写回当前页", ShutdownDuringGuardCancels)
                .Add("nav.navigate", "建页期间关停：回收新页与新 VM，不写回当前页", ShutdownDuringCreateReclaims);
            runner
                .Add("nav.state", "Seed 接管页面并退订被替换者", SeedTracksAndDetaches)
                .Add("nav.state", "Shutdown 清空追踪并退订当前页与 VM", ShutdownClearsAndDetaches)
                .Add("nav.state", "ShutdownAsync 等待在途导航结束后再清理", ShutdownAsyncWaitsForInFlight);
        }

        private static void DetachIsIdempotent()
        {
            var viewModel = new NavDetachableViewModel();

            viewModel.Detach();
            viewModel.Detach();

            Assert.Equal(1, viewModel.DetachCount, "OnDetach 被重复执行。");
            Assert.True(viewModel.IsDetached, "Detach 之后应处于已退订状态。");
        }

        private static void RulesAcceptValidRegistration()
        {
            foreach (var pageType in new[] { typeof(NavTestPage), typeof(NavPageWithDefaultParam) })
            {
                var violations = PageRegistrationRules.Validate(
                    pageType,
                    typeof(NavTestViewModel),
                    typeof(object),
                    _ => false);

                Assert.SequenceEqual(Array.Empty<string>(), violations, $"{pageType.Name} 不应有违规项。");
            }

            var withService = PageRegistrationRules.Validate(
                typeof(NavPageWithInjectedService),
                typeof(NavTestViewModel),
                typeof(object),
                t => t == typeof(Uri));

            Assert.SequenceEqual(Array.Empty<string>(), withService, "可解析服务参数应被接受。");
        }

        private static void RulesReportViolations()
        {
            static bool Contains(IReadOnlyList<string> violations, string fragment)
                => violations.Any(v => v.Contains(fragment, StringComparison.Ordinal));

            var cases = new (string Name, Type? Page, Type? ViewModel, Type Base, string Fragment)[]
            {
                ("缺页面类型", null, typeof(NavTestViewModel), typeof(object), "页面类型为空"),
                ("缺 ViewModel", typeof(NavTestPage), null, typeof(object), "没有登记 ViewModel"),
                ("非 public 页", typeof(NavInternalPage), typeof(NavTestViewModel), typeof(object), "必须是 public"),
                ("抽象页", typeof(NavAbstractPage), typeof(NavTestViewModel), typeof(object), "抽象类"),
                ("非 Page 子类", typeof(NavTestPage), typeof(NavTestViewModel), typeof(IDisposable), "不是 IDisposable 的子类"),
                ("未实现 IPageViewModelHost", typeof(NavPageWithoutHost), typeof(NavTestViewModel), typeof(object), "必须实现 IPageViewModelHost"),
                ("页面未实现 IDetachable", typeof(NavPageWithoutDetach), typeof(NavTestViewModel), typeof(object), "必须实现 IDetachable"),
                ("object 参数不算 VM 参数", typeof(NavPageWithObjectParameter), typeof(NavTestViewModel), typeof(object), "恰好有一个可接收"),
                ("IDetachable 参数不算 VM 参数", typeof(NavPageWithInterfaceParameter), typeof(NavTestViewModel), typeof(object), "恰好有一个可接收"),
                ("无 public 构造", typeof(NavPageWithoutPublicCtor), typeof(NavTestViewModel), typeof(object), "恰好有一个 public 构造"),
                ("两个 public 构造", typeof(NavPageWithTwoCtors), typeof(NavTestViewModel), typeof(object), "恰好有一个 public 构造"),
                ("构造参数不可解析", typeof(NavPageWithUnknownDependency), typeof(NavTestViewModel), typeof(object), "既不是登记 ViewModel"),
                ("VM 未实现 IDetachable", typeof(NavTestPage), typeof(NavPlainViewModel), typeof(object), "必须实现 IDetachable"),
            };

            foreach (var item in cases)
            {
                var violations = PageRegistrationRules.Validate(item.Page, item.ViewModel, item.Base, _ => false);

                Assert.True(
                    Contains(violations, item.Fragment),
                    $"用例“{item.Name}”没有给出预期违规项（期望包含“{item.Fragment}”），实际：{string.Join(" | ", violations)}");
            }

            var noViewModelParameter = PageRegistrationRules.Validate(
                typeof(NavPageWithResolvableButNoViewModel),
                typeof(NavTestViewModel),
                typeof(object),
                _ => true);

            Assert.True(
                Contains(noViewModelParameter, "恰好有一个可接收"),
                "构造中没有 VM 参数时应被指出。");
        }

        private static void GuardDeniedKeepsContent()
        {
            var created = false;
            var host = new NavTestHost();
            var navigator = new PageNavigator((_, _) =>
            {
                created = true;
                return new NavTestPage(new NavTestViewModel());
            });

            var result = navigator
                .NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel), _ => Task.FromResult(false))
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.GuardDenied, result);
            Assert.False(created, "守卫拒绝后不应创建页面。");
            Assert.Null(host.Content, "守卫拒绝后内容不应改变。");
            Assert.Null(navigator.CurrentPage, "守卫拒绝后当前页不应改变。");
        }

        private static void CreateFailedKeepsContent()
        {
            var log = new List<string>();
            var host = new NavTestHost(log);
            var oldViewModel = new NavTestViewModel(log);
            var oldPage = new NavTestPage(oldViewModel, log);
            host.Content = oldPage;

            Exception? reported = null;
            var navigator = new PageNavigator(
                (_, _) => throw new InvalidOperationException("建页失败"),
                createFailed: (_, ex) => reported = ex);

            var result = navigator
                .NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel))
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.CreateFailed, result);
            Assert.True(reported is not null, "建页失败应上报。");
            Assert.Equal(oldPage, host.Content, "建页失败后内容不应改变。");
            Assert.Equal(0, oldViewModel.DetachCount, "建页失败不应退订旧 VM。");
            Assert.Equal(0, oldPage.DetachCount, "建页失败不应退订旧页。");
            Assert.Null(navigator.CurrentPage, "未接管过的页面不应被登记为当前页。");
        }

        private static void SuccessOrdersCreateSetThenDetach()
        {
            var log = new List<string>();
            var host = new NavTestHost(log);
            var navigator = new PageNavigator((_, _) =>
            {
                log.Add("create");
                return new NavTestPage(new NavTestViewModel(log), log);
            });

            var first = navigator
                .NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel))
                .GetAwaiter()
                .GetResult();
            Assert.Equal(PageNavigationResult.Succeeded, first);

            var firstPage = (NavTestPage)navigator.CurrentPage!;
            var firstViewModel = firstPage.ViewModel;
            log.Clear();

            object? guardArgument = "未调用";
            var second = navigator
                .NavigateAsync(
                    host,
                    typeof(NavTestPage),
                    typeof(NavTestViewModel),
                    current =>
                    {
                        guardArgument = current;
                        return Task.FromResult(true);
                    })
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.Succeeded, second);
            Assert.SequenceEqual(
                new[] { "create", "set", "page-detach", "detach" },
                log,
                "换页顺序应为 建页 → 设置内容 → 退订旧页 → 退订旧 VM。");
            Assert.Equal(1, firstViewModel.DetachCount, "旧 VM 应被退订一次。");
            Assert.Equal(1, firstPage.DetachCount, "旧页应被退订一次。");
            Assert.True(ReferenceEquals(guardArgument, firstPage), "离开守卫应收到当前页。");
            Assert.Equal(typeof(NavTestPage), navigator.CurrentPageType);
        }

        private static void GuardContinuationKeepsContext()
        {
            var context = new InlineSynchronizationContext();
            var original = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);

            try
            {
                SynchronizationContext? seenInFactory = null;
                var navigator = new PageNavigator((_, _) =>
                {
                    seenInFactory = SynchronizationContext.Current;
                    return new NavTestPage(new NavTestViewModel());
                });

                var result = navigator
                    .NavigateAsync(
                        new NavTestHost(),
                        typeof(NavTestPage),
                        typeof(NavTestViewModel),
                        async _ =>
                        {
                            await Task.Yield();
                            return true;
                        })
                    .GetAwaiter()
                    .GetResult();

                Assert.Equal(PageNavigationResult.Succeeded, result);
                Assert.True(
                    ReferenceEquals(context, seenInFactory),
                    "守卫 await 之后应回到调用方的同步上下文（不得 ConfigureAwait(false)）。");
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(original);
            }
        }

        private static void ConcurrentNavigationsReturnBusy()
        {
            RunConcurrentNavigations().GetAwaiter().GetResult();
        }

        private static async Task RunConcurrentNavigations()
        {
            var firstGuardEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseGuard = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var active = 0;
            var maxActive = 0;
            NavTestViewModel? firstViewModel = null;

            var navigator = new PageNavigator((pageType, _) =>
            {
                var now = Interlocked.Increment(ref active);
                if (now > maxActive)
                {
                    maxActive = now;
                }

                Thread.Sleep(20);
                Interlocked.Decrement(ref active);

                if (pageType == typeof(NavTestPage))
                {
                    firstViewModel = new NavTestViewModel();
                    return new NavTestPage(firstViewModel);
                }

                return new NavSecondTestPage(new NavTestViewModel());
            });

            var host1 = new NavTestHost();
            var host2 = new NavTestHost();

            var first = navigator.NavigateAsync(
                host1,
                typeof(NavTestPage),
                typeof(NavTestViewModel),
                async _ =>
                {
                    firstGuardEntered.TrySetResult();
                    await releaseGuard.Task.ConfigureAwait(false);
                    return true;
                });

            await firstGuardEntered.Task.ConfigureAwait(false);

            var second = navigator.NavigateAsync(host2, typeof(NavSecondTestPage), typeof(NavTestViewModel));
            releaseGuard.TrySetResult();

            var results = await Task.WhenAll(first, second).ConfigureAwait(false);

            Assert.Equal(PageNavigationResult.Succeeded, results[0]);
            Assert.Equal(PageNavigationResult.Busy, results[1], "导航进行中的第二次请求应直接返回 Busy。");
            Assert.Equal(1, maxActive, "建页不得并发执行。");
            Assert.NotNull(firstViewModel);
            Assert.Equal(0, firstViewModel!.DetachCount, "Busy 请求未建页，不应退订当前 VM。");
            Assert.Equal(typeof(NavTestPage), navigator.CurrentPageType);
            Assert.True(ReferenceEquals(host1.Content, navigator.CurrentPage), "Busy 请求不应改变宿主内容。");
        }

        private static void ShutdownAsyncWaitsForInFlight()
        {
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var page = new NavTestPage(new NavTestViewModel());

            var navigator = new PageNavigator((_, _) => page);
            var navigation = navigator.NavigateAsync(
                new NavTestHost(),
                typeof(NavTestPage),
                typeof(NavTestViewModel),
                async _ =>
                {
                    entered.TrySetResult();
                    await release.Task.ConfigureAwait(false);
                    return true;
                });

            entered.Task.GetAwaiter().GetResult();
            var shutdown = navigator.ShutdownAsync();
            Assert.False(shutdown.IsCompleted, "在途导航未结束时 ShutdownAsync 不应完成。");

            release.TrySetResult();
            Assert.Equal(
                PageNavigationResult.Cancelled,
                navigation.GetAwaiter().GetResult(),
                "ShutdownAsync 先置关停标记，在途导航不得写回页面。");
            shutdown.GetAwaiter().GetResult();

            Assert.Null(navigator.CurrentPage, "ShutdownAsync 完成后应清空当前页。");
            Assert.Equal(0, page.DetachCount, "在途导航被取消，页面未创建，不应产生页级退订。");
            Assert.Equal(0, page.ViewModel.DetachCount, "在途导航被取消，VM 未创建，不应产生 VM 退订。");
        }

        private static void ShutdownDuringGuardCancels()
        {
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var created = false;
            var navigator = new PageNavigator((_, _) =>
            {
                created = true;
                return new NavTestPage(new NavTestViewModel());
            });

            var task = navigator.NavigateAsync(
                new NavTestHost(),
                typeof(NavTestPage),
                typeof(NavTestViewModel),
                async _ =>
                {
                    entered.TrySetResult();
                    await release.Task.ConfigureAwait(false);
                    return true;
                });

            entered.Task.GetAwaiter().GetResult();
            navigator.Shutdown();
            release.TrySetResult();

            var result = task.GetAwaiter().GetResult();

            Assert.Equal(PageNavigationResult.Cancelled, result, "关停后的导航应返回 Cancelled。");
            Assert.False(created, "守卫挂起期间关停，不应再创建页面。");
            Assert.Null(navigator.CurrentPage, "关停后不得写回当前页。");
        }

        private static void ShutdownDuringCreateReclaims()
        {
            NavTestPage? createdPage = null;
            PageNavigator? navigator = null;
            var host = new NavTestHost();

            navigator = new PageNavigator((_, _) =>
            {
                createdPage = new NavTestPage(new NavTestViewModel());
                navigator!.Shutdown();     // 模拟建页过程中窗口关闭
                return createdPage;
            });

            var result = navigator
                .NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel))
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.Cancelled, result);
            Assert.NotNull(createdPage);
            Assert.Equal(1, createdPage!.DetachCount, "已建好的新页应被回收。");
            Assert.Equal(1, createdPage.ViewModel.DetachCount, "新 VM 应被回收。");
            Assert.Null(host.Content, "关停后不得写入内容。");
            Assert.Null(navigator.CurrentPage, "关停后不得写回当前页。");
        }

        private static void ContentFailedRestoresAndDetachesNew()
        {
            var log = new List<string>();
            var host = new NavTestHost(log);
            NavTestPage? newPage = null;
            Exception? reported = null;

            var navigator = new PageNavigator(
                (_, _) =>
                {
                    newPage = new NavTestPage(new NavTestViewModel(log), log);
                    return newPage;
                },
                contentFailed: (_, ex) => reported = ex);

            navigator.NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel)).GetAwaiter().GetResult();
            var oldPage = (NavTestPage)navigator.CurrentPage!;
            var oldViewModel = oldPage.ViewModel;
            log.Clear();

            host.ThrowOnSet = true;
            newPage = null;

            var result = navigator
                .NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel))
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.ContentFailed, result);
            Assert.True(reported is not null, "内容替换失败应上报。");
            Assert.True(ReferenceEquals(oldPage, host.Content), "内容替换失败后应恢复旧页面。");
            Assert.NotNull(newPage);
            Assert.Equal(1, newPage!.DetachCount, "内容替换失败后应退订新页。");
            Assert.Equal(1, newPage.ViewModel.DetachCount, "内容替换失败后应退订新 VM。");
            Assert.Equal(0, oldViewModel.DetachCount, "内容替换失败不应退订旧 VM。");
            Assert.Equal(0, oldPage.DetachCount, "内容替换失败不应退订旧页。");
            Assert.True(ReferenceEquals(oldPage, navigator.CurrentPage), "失败后当前页应保持不变。");
        }

        private static void DetachThrowDoesNotAffectResult()
        {
            var host = new NavTestHost();
            Type? reportedType = null;
            var reported = 0;
            var navigator = new PageNavigator(
                (pageType, _) => pageType == typeof(NavSecondTestPage)
                    ? new NavSecondTestPage(new NavTestViewModel())
                    : new NavTestPage(new NavTestViewModel()),
                detachFailed: (pageType, _) =>
                {
                    reported++;
                    reportedType = pageType;
                });

            navigator.NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel)).GetAwaiter().GetResult();
            var oldPage = (NavTestPage)navigator.CurrentPage!;
            oldPage.ViewModel.ThrowOnDetach = new InvalidOperationException("退订失败");

            var result = navigator
                .NavigateAsync(host, typeof(NavSecondTestPage), typeof(NavTestViewModel))
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.Succeeded, result, "退订抛异常不应改变换页结论。");
            Assert.Equal(1, reported, "页面级退订抛异常应先被上报一次。");
            Assert.Equal(typeof(NavTestPage), reportedType, "退订失败应上报被退订的旧页类型。");
            Assert.True(ReferenceEquals(host.Content, navigator.CurrentPage), "内容应已换成新页。");
        }

        private static void NullPageIsCreateFailed()
        {
            Exception? reported = null;
            var navigator = new PageNavigator(
                (_, _) => null!,
                createFailed: (_, ex) => reported = ex);

            var host = new NavTestHost();
            var result = navigator
                .NavigateAsync(host, typeof(NavTestPage), typeof(NavTestViewModel))
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.CreateFailed, result);
            Assert.True(reported is InvalidOperationException, "工厂返回 null 应以 InvalidOperationException 上报。");
            Assert.Null(host.Content);
            Assert.Null(navigator.CurrentPage);
        }

        private static void SeedTracksAndDetaches()
        {
            var seededViewModel = new NavTestViewModel();
            var seededPage = new NavTestPage(seededViewModel);
            var navigator = new PageNavigator((_, _) => new NavSecondTestPage(new NavTestViewModel()));

            navigator.Seed(seededPage, seededViewModel);

            // 非 IPageViewModelHost 的页面不允许被接管。
            Assert.Throws<ArgumentException>(() => navigator.Seed(new NavPlainViewModel(), null));

            Assert.True(ReferenceEquals(seededPage, navigator.CurrentPage));
            Assert.Equal(typeof(NavTestPage), navigator.CurrentPageType);
            Assert.True(ReferenceEquals(seededViewModel, navigator.CurrentViewModel));

            var result = navigator
                .NavigateAsync(new NavTestHost(), typeof(NavSecondTestPage), typeof(NavTestViewModel))
                .GetAwaiter()
                .GetResult();

            Assert.Equal(PageNavigationResult.Succeeded, result);
            Assert.Equal(1, seededPage.DetachCount, "被替换的种子页应退订一次。");
            Assert.Equal(1, seededViewModel.DetachCount, "被替换的种子 VM 应退订一次。");
        }

        private static void ShutdownClearsAndDetaches()
        {
            var viewModel = new NavTestViewModel();
            var page = new NavTestPage(viewModel);
            var navigator = new PageNavigator((_, _) => new NavTestPage(new NavTestViewModel()));
            navigator.Seed(page, viewModel);

            navigator.Shutdown();

            Assert.Null(navigator.CurrentPage);
            Assert.Null(navigator.CurrentPageType);
            Assert.Null(navigator.CurrentViewModel);
            Assert.Equal(1, page.DetachCount);
            Assert.Equal(1, viewModel.DetachCount);

            // 重复关停无副作用。
            navigator.Shutdown();
            Assert.Equal(1, page.DetachCount);
            Assert.Equal(1, viewModel.DetachCount);
        }

        /// <summary>把 Post 直接内联执行的同步上下文，用来验证 await 后回到了同一个上下文。</summary>
        private sealed class InlineSynchronizationContext : SynchronizationContext
        {
            public override void Post(SendOrPostCallback d, object? state) => d(state);
        }
    }

    // ---- 测试替身：页面必须是 public 顶层类型，登记规则才会按生产标准判定 ----

    public sealed class NavTestPage : IPageViewModelHost, IDetachable
    {
        private readonly List<string>? _log;

        public NavTestPage(NavTestViewModel viewModel, List<string>? log = null)
        {
            ViewModel = viewModel;
            _log = log;
        }

        public NavTestViewModel ViewModel { get; }

        public int DetachCount { get; private set; }

        object? IPageViewModelHost.ViewModel => ViewModel;

        public void Detach()
        {
            DetachCount++;
            _log?.Add("page-detach");
        }
    }

    public sealed class NavSecondTestPage : IPageViewModelHost, IDetachable
    {
        public NavSecondTestPage(NavTestViewModel viewModel) => ViewModel = viewModel;

        public NavTestViewModel ViewModel { get; }

        public int DetachCount { get; private set; }

        object? IPageViewModelHost.ViewModel => ViewModel;

        public void Detach() => DetachCount++;
    }

    public sealed class NavPageWithDefaultParam : IPageViewModelHost, IDetachable
    {
        public NavPageWithDefaultParam(NavTestViewModel viewModel, int fontSize = 12)
        {
            ViewModel = viewModel;
            _ = fontSize;
        }

        public NavTestViewModel ViewModel { get; }

        public int DetachCount { get; private set; }

        object? IPageViewModelHost.ViewModel => ViewModel;

        public void Detach() => DetachCount++;
    }

    public sealed class NavPageWithInjectedService : IPageViewModelHost, IDetachable
    {
        public NavPageWithInjectedService(NavTestViewModel viewModel, Uri service)
        {
            ViewModel = viewModel;
            _ = service;
        }

        public NavTestViewModel ViewModel { get; }

        public int DetachCount { get; private set; }

        object? IPageViewModelHost.ViewModel => ViewModel;

        public void Detach() => DetachCount++;
    }

    public sealed class NavPageWithoutHost
    {
        public NavPageWithoutHost(NavTestViewModel viewModel) => _ = viewModel;
    }

    public sealed class NavPageWithoutDetach : IPageViewModelHost
    {
        public NavPageWithoutDetach(NavTestViewModel viewModel) => ViewModel = viewModel;

        public NavTestViewModel ViewModel { get; }

        object? IPageViewModelHost.ViewModel => ViewModel;
    }

    public sealed class NavPageWithObjectParameter : IPageViewModelHost, IDetachable
    {
        public NavPageWithObjectParameter(object viewModel) => _ = viewModel;

        public object? ViewModel => null;

        public void Detach()
        {
        }
    }

    public sealed class NavPageWithInterfaceParameter : IPageViewModelHost, IDetachable
    {
        public NavPageWithInterfaceParameter(IDetachable viewModel) => _ = viewModel;

        public object? ViewModel => null;

        public void Detach()
        {
        }
    }

    public sealed class NavPageWithResolvableButNoViewModel : IPageViewModelHost, IDetachable
    {
        public NavPageWithResolvableButNoViewModel(Uri service) => _ = service;

        public object? ViewModel => null;

        public void Detach()
        {
        }
    }

    internal sealed class NavInternalPage : IPageViewModelHost, IDetachable
    {
        public NavInternalPage(NavTestViewModel viewModel) => ViewModel = viewModel;

        public NavTestViewModel ViewModel { get; }

        object? IPageViewModelHost.ViewModel => ViewModel;

        public void Detach()
        {
        }
    }

    public sealed class NavDetachableViewModel : DetachableViewModelBase
    {
        public int DetachCount { get; private set; }

        protected override void OnDetach() => DetachCount++;
    }

    public sealed class NavTestViewModel : IDetachable
    {
        private readonly List<string>? _log;

        public NavTestViewModel(List<string>? log = null) => _log = log;

        public int DetachCount { get; private set; }

        public Exception? ThrowOnDetach { get; set; }

        public void Detach()
        {
            DetachCount++;
            _log?.Add("detach");

            if (ThrowOnDetach is not null)
            {
                throw ThrowOnDetach;
            }
        }
    }

    public sealed class NavPlainViewModel
    {
    }

    public sealed class NavTestHost : IContentHost
    {
        private readonly List<string>? _log;
        private object? _content;

        public NavTestHost(List<string>? log = null) => _log = log;

        public bool ThrowOnSet { get; set; }

        public object? Content
        {
            get => _content;
            set
            {
                if (ThrowOnSet && value is not null)
                {
                    throw new InvalidOperationException("宿主拒绝设置内容。");
                }

                _content = value;
                _log?.Add("set");
            }
        }
    }

    public abstract class NavAbstractPage
    {
        protected NavAbstractPage()
        {
        }
    }

    public sealed class NavPageWithoutPublicCtor
    {
        private NavPageWithoutPublicCtor()
        {
        }
    }

    public sealed class NavPageWithTwoCtors
    {
        public NavPageWithTwoCtors()
        {
        }

        public NavPageWithTwoCtors(NavTestViewModel viewModel) => _ = viewModel;
    }

    public sealed class NavPageWithUnknownDependency : IPageViewModelHost
    {
        public NavPageWithUnknownDependency(NavTestViewModel viewModel, Random dependency)
        {
            ViewModel = viewModel;
            _ = dependency;
        }

        public NavTestViewModel ViewModel { get; }

        object? IPageViewModelHost.ViewModel => ViewModel;
    }
}
