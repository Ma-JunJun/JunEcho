using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using CommonModel.Common.Navigation;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// b2 工厂与护栏：构造形状判定、工厂创建归属、Frame 内容宿主唯一赋值点、
    /// 登记校验启动期接线，以及三个已迁移页面的构造注入约束。
    /// </summary>
    internal static class NavigationFactoryTests
    {
        private static readonly string[] FrameContentWhitelist =
        {
            "Navigation/FrameContentHost.cs",
        };

        internal static void Register(TestRunner runner)
        {
            runner
                .Add("nav.factory", "无参构造不再支持，判定为 Invalid", ParameterlessShapeInvalid)
                .Add("nav.factory", "精确匹配 VM 参数判定为 ViewModelInjected", ModernShapeDetected)
                .Add("nav.factory", "服务与默认值参数不影响新式判定", ServiceAndDefaultParametersAccepted)
                .Add("nav.factory", "缺少或重复 VM 参数判定为 Invalid", ViewModelParameterCountInvalid)
                .Add("nav.factory", "不可解析参数、无构造或多个构造判定为 Invalid", ConstructorShapeInvalid);

            runner
                .Add("nav.guard", "JunEcho 源码不含 Activator.CreateInstance，PageFactory 使用 ActivatorUtilities", FactoryOwnsActivation)
                .Add("nav.guard", "frame.Content 赋值只允许出现在 FrameContentHost", FrameContentAssignedOnlyInHost)
                .Add("nav.guard", "PageRegistrar.Validate 只在 App 启动期接线", RegistrarValidateWiredInApp)
                .Add("nav.guard", "App 启动期校验不提前构造通知服务", StartupValidationDoesNotEagerlyCreateNotifications)
                .Add("nav.guard", "JunEcho 源码不得出现 .Navigate(", NoFrameNavigateAnywhere)
                .Add("nav.guard", "SettingsPage 不得残留 Navigating 拦截与 _allowLeave", SettingsPageHasNoNavigatingHook)
                .Add("nav.guard", "SettingsPage 离开确认不缓存 faulted task", SettingsPageLeaveTaskSelfHeals)
                .Add("nav.guard", "ScriptPage 改为构造注入且页级 Detach 不碰 VM", ScriptPageMigratedToConstructorInjection)
                .Add("nav.guard", "三个已迁移页面都使用构造注入", MigratedPagesUseConstructorInjection)
                .Add("nav.guard", "ScriptPageVM 通知服务使用 Lazy 且容器已注册", ScriptPageVmUsesLazyNotifications);
        }

        private static void ParameterlessShapeInvalid()
        {
            var plan = PageFactoryPlan.Create(
                typeof(NavFactoryParameterlessPage),
                typeof(NavTestViewModel),
                _ => false);

            Assert.True(plan.IsInvalid, $"无参构造应判定为 Invalid，实际 {plan.Kind}：{plan.Describe()}");
            Assert.Equal(PageCtorShapeKind.Invalid, plan.Kind);
            Assert.Equal(-1, plan.ViewModelParameterIndex, "无参构造不应有 VM 参数位置。");
            Assert.NotNull(plan.Constructor, "Invalid 计划仍应记录被检查的 public 构造。");
            Assert.True(
                plan.Violations.Any(v => v.Contains("无参构造", StringComparison.Ordinal)),
                $"无参构造应给出明确原因，实际：{string.Join(" | ", plan.Violations)}");
        }

        private static void ModernShapeDetected()
        {
            var plan = PageFactoryPlan.Create(
                typeof(NavTestPage),
                typeof(NavTestViewModel),
                _ => false);

            Assert.True(plan.IsViewModelInjected, $"单个 VM 参数应判定为新式，实际 {plan.Kind}：{plan.Describe()}");
            Assert.Equal(PageCtorShapeKind.ViewModelInjected, plan.Kind);
            Assert.Equal(0, plan.ViewModelParameterIndex);
            Assert.NotNull(plan.Constructor);
            Assert.Equal(0, plan.Violations.Count);
        }

        private static void ServiceAndDefaultParametersAccepted()
        {
            var withService = PageFactoryPlan.Create(
                typeof(NavPageWithInjectedService),
                typeof(NavTestViewModel),
                type => type == typeof(Uri));
            Assert.True(withService.IsViewModelInjected, $"可解析服务参数应被接受：{withService.Describe()}");

            var withDefault = PageFactoryPlan.Create(
                typeof(NavPageWithDefaultParam),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(withDefault.IsViewModelInjected, $"带默认值的参数应被接受：{withDefault.Describe()}");

            var withoutService = PageFactoryPlan.Create(
                typeof(NavPageWithInjectedService),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(withoutService.IsInvalid, "不可解析且无默认值的服务参数应判定为 Invalid。");

            var withLazyService = PageFactoryPlan.Create(
                typeof(NavPageWithLazyService),
                typeof(NavTestViewModel),
                type => type == typeof(Lazy<Uri>));
            Assert.True(
                withLazyService.IsViewModelInjected,
                $"Lazy<T> 在容器可解析时应作为服务参数接受：{withLazyService.Describe()}");
        }

        private static void ViewModelParameterCountInvalid()
        {
            var noViewModel = PageFactoryPlan.Create(
                typeof(NavPageWithResolvableButNoViewModel),
                typeof(NavTestViewModel),
                type => type == typeof(Uri));
            Assert.True(noViewModel.IsInvalid, "只有服务参数、没有 VM 参数时应判定为 Invalid。");
            Assert.True(
                noViewModel.Violations.Any(v => v.Contains("恰好有一个", StringComparison.Ordinal)),
                $"缺少 VM 参数应被指出，实际：{string.Join(" | ", noViewModel.Violations)}");

            var twoViewModels = PageFactoryPlan.Create(
                typeof(NavFactoryTwoViewModelPage),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(twoViewModels.IsInvalid, "两个 VM 参数应判定为 Invalid。");
            Assert.True(
                twoViewModels.Violations.Any(v => v.Contains("恰好有一个", StringComparison.Ordinal)),
                $"重复 VM 参数应被指出，实际：{string.Join(" | ", twoViewModels.Violations)}");
        }

        private static void ConstructorShapeInvalid()
        {
            var withoutPublicCtor = PageFactoryPlan.Create(
                typeof(NavPageWithoutPublicCtor),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(withoutPublicCtor.IsInvalid, "没有 public 构造应判定为 Invalid。");

            var twoConstructors = PageFactoryPlan.Create(
                typeof(NavPageWithTwoCtors),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(twoConstructors.IsInvalid, "多个 public 构造应判定为 Invalid。");

            var unknownDependency = PageFactoryPlan.Create(
                typeof(NavPageWithUnknownDependency),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(unknownDependency.IsInvalid, "不可解析依赖应判定为 Invalid。");

            var objectParameter = PageFactoryPlan.Create(
                typeof(NavPageWithObjectParameter),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(objectParameter.IsInvalid, "类型不精确匹配的 object 参数不应算作 VM 参数。");

            var interfaceParameter = PageFactoryPlan.Create(
                typeof(NavPageWithInterfaceParameter),
                typeof(NavTestViewModel),
                _ => false);
            Assert.True(interfaceParameter.IsInvalid, "接口参数不应算作 VM 参数。");
        }

        private static void FactoryOwnsActivation()
        {
            var factory = ReadJunEcho("Navigation", "PageFactory.cs");
            Assert.True(
                factory.Contains("ActivatorUtilities", StringComparison.Ordinal),
                "PageFactory 必须使用 ActivatorUtilities 创建新式页面。");

            var offenders = EnumerateJunEchoSourceFiles()
                .Where(file => StripComments(File.ReadAllText(file))
                    .Contains("Activator.CreateInstance", StringComparison.Ordinal))
                .Select(file => Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(
                0,
                offenders.Length,
                $"JunEcho 源码不得再出现 Activator.CreateInstance：{string.Join("、", offenders)}");

            var navigation = ReadJunEcho("Services", "Impl", "NavigationService.cs");
            Assert.False(
                navigation.Contains("ActivatorUtilities", StringComparison.Ordinal),
                "NavigationService 不得直接创建页面，页面创建只能进 PageFactory。");
        }

        private static void FrameContentAssignedOnlyInHost()
        {
            var hits = EnumerateJunEchoSourceFiles()
                .Where(file => StripComments(File.ReadAllText(file))
                    .Contains("frame.Content =", StringComparison.Ordinal))
                .Select(file => Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            Assert.SequenceEqual(
                FrameContentWhitelist.OrderBy(path => path, StringComparer.Ordinal),
                hits,
                $"frame.Content 赋值只允许出现在 {string.Join("、", FrameContentWhitelist)}，实际：{string.Join("、", hits)}");
        }

        private static void NoFrameNavigateAnywhere()
        {
            var offenders = EnumerateJunEchoSourceFiles()
                .Where(file => StripComments(File.ReadAllText(file))
                    .Contains(".Navigate(", StringComparison.Ordinal))
                .Select(file => Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'))
                .ToArray();

            Assert.Equal(
                0,
                offenders.Length,
                $"导航必须统一走 PageNavigator，不得再直接调用 Frame.Navigate：{string.Join("、", offenders)}");
        }

        private static void SettingsPageHasNoNavigatingHook()
        {
            var settings = ReadJunEcho("Views", "Base", "SettingsPage.xaml.cs");
            Assert.False(
                settings.Contains("Navigating", StringComparison.Ordinal),
                "SettingsPage 不得再挂接 Frame.Navigating。");
            Assert.False(
                settings.Contains("_allowLeave", StringComparison.Ordinal),
                "SettingsPage 不得保留旧的自助放行标记。");
        }

        private static void SettingsPageLeaveTaskSelfHeals()
        {
            var settings = ReadJunEcho("Views", "Base", "SettingsPage.xaml.cs");
            Assert.False(
                settings.Contains("??=", StringComparison.Ordinal),
                "禁止用 ??= 缓存任务：faulted task 会被永久留存。");
            Assert.True(
                settings.Contains("_leaveTask = null;", StringComparison.Ordinal),
                "调用方必须在结束或异常后清空 _leaveTask。");
            Assert.True(
                settings.Contains("catch (Exception", StringComparison.Ordinal),
                "离开确认必须捕获对话框异常并返回 false，允许下一次自愈重试。");
        }

        private static void ScriptPageMigratedToConstructorInjection()
        {
            var page = ReadJunEcho("Views", "Pages", "ScriptPage.xaml.cs");
            Assert.False(
                page.Contains("App.Current.Services", StringComparison.Ordinal),
                "ScriptPage 不得再回查容器。");
            Assert.True(
                page.Contains("IPageViewModelHost", StringComparison.Ordinal),
                "ScriptPage 必须实现 IPageViewModelHost。");
            Assert.True(
                page.Contains("IDetachable", StringComparison.Ordinal),
                "ScriptPage 必须实现页级 IDetachable。");
            Assert.True(
                page.Contains("ThemeScope.SetRegion", StringComparison.Ordinal),
                "ScriptPage 应使用声明式主题作用域，回滚重挂时自动恢复。");
            Assert.False(
                page.Contains("ViewModel.Detach()", StringComparison.Ordinal),
                "页级 Detach 不得调用 ViewModel.Detach，VM 退订只由导航器负责。");
        }

        private static void MigratedPagesUseConstructorInjection()
        {
            var pages = new[]
            {
                (File: "Views/Pages/ScriptPage.xaml.cs", Page: "ScriptPage", Vm: "ScriptPageVM"),
                (File: "Views/Pages/EmojiPage.xaml.cs", Page: "EmojiPage", Vm: "EmojiPageVM"),
                (File: "Views/Base/SettingsPage.xaml.cs", Page: "SettingsPage", Vm: "SettingsPageVM"),
            };

            foreach (var page in pages)
            {
                var text = StripComments(ReadJunEcho(page.File.Split('/')));

                var constructors = Regex.Matches(
                    text,
                    $@"public\s+{page.Page}\s*\((?<parameters>[^)]*)\)",
                    RegexOptions.Singleline);
                Assert.Equal(1, constructors.Count, $"{page.Page} 必须恰好有一个 public 构造。");

                var parameters = constructors[0].Groups["parameters"].Value;
                Assert.True(
                    Regex.IsMatch(parameters, $@"\b{page.Vm}\s+\w+"),
                    $"{page.Page} 构造必须接收登记的 {page.Vm}。实际参数：{parameters.Trim()}");

                Assert.False(
                    Regex.IsMatch(text, $@"public\s+{page.Page}\s*\(\s*\)"),
                    $"{page.Page} 不得保留 legacy 无参构造。");

                var initializeIndex = text.IndexOf("InitializeComponent()", StringComparison.Ordinal);
                var viewModelIndex = text.IndexOf("ViewModel = viewModel", StringComparison.Ordinal);
                Assert.True(initializeIndex >= 0, $"{page.Page} 未找到 InitializeComponent()。");
                Assert.True(viewModelIndex >= 0, $"{page.Page} 未在构造中赋值 ViewModel。");
                Assert.True(
                    viewModelIndex < initializeIndex,
                    $"{page.Page} 的 ViewModel 赋值必须在 InitializeComponent() 之前。");

                Assert.True(
                    text.Contains("IPageViewModelHost", StringComparison.Ordinal),
                    $"{page.Page} 必须实现 IPageViewModelHost。");
                Assert.True(
                    text.Contains("IDetachable", StringComparison.Ordinal),
                    $"{page.Page} 必须实现页级 IDetachable。");
            }
        }

        private static void ScriptPageVmUsesLazyNotifications()
        {
            var vm = StripComments(ReadJunEcho("ViewModel", "Pages", "ScriptPageVM.cs"));
            Assert.True(
                vm.Contains("Lazy<INotificationService> notifications", StringComparison.Ordinal),
                "ScriptPageVM 构造必须接收 Lazy<INotificationService>，避免建页时提前创建通知窗口。");
            Assert.False(
                vm.Contains("INotificationService notifications", StringComparison.Ordinal),
                "ScriptPageVM 不得再直接注入 INotificationService。");

            var app = StripComments(ReadJunEcho("App.xaml.cs"));
            Assert.True(
                app.Contains("AddSingleton<Lazy<INotificationService>>", StringComparison.Ordinal),
                "容器必须显式注册 Lazy<INotificationService>。");
        }

        private static void StartupValidationDoesNotEagerlyCreateNotifications()
        {
            var app = StripComments(ReadJunEcho("App.xaml.cs"));
            Assert.True(
                app.Contains("IServiceProviderIsService", StringComparison.Ordinal),
                "App 启动期必须使用 IServiceProviderIsService 探测服务注册。");
            Assert.True(
                Regex.IsMatch(
                    app,
                    @"GetService<IServiceProviderIsService>\(\)\s*\?\?\s*throw"),
                "IServiceProviderIsService 缺失时必须显式抛清晰异常，不能静默把服务参数判违规。");
            Assert.True(
                app.Contains("PageRegistrar.Validate(type => serviceProbe.IsService(type))", StringComparison.Ordinal),
                "PageRegistrar.Validate 必须使用探测结果，不得解析具体服务实例。");
            Assert.False(
                app.Contains("GetService(type)", StringComparison.Ordinal),
                "启动期校验不得用 GetService(type) 探测服务，避免提前构造通知服务。");
            Assert.False(
                app.Contains("GetRequiredService(type)", StringComparison.Ordinal),
                "启动期校验不得用 GetRequiredService(type) 探测服务。");
        }

        private static void RegistrarValidateWiredInApp()
        {
            var hits = EnumerateJunEchoSourceFiles()
                .Where(file => !string.Equals(
                    Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'),
                    "Navigation/PageRegistrar.cs",
                    StringComparison.Ordinal))
                .Where(file => StripComments(File.ReadAllText(file))
                    .Contains("PageRegistrar.Validate", StringComparison.Ordinal))
                .Select(file => Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            Assert.SequenceEqual(
                new[] { "App.xaml.cs" },
                hits,
                $"PageRegistrar.Validate 只允许在 App 启动期接线，实际：{string.Join("、", hits)}");
        }

        private static IEnumerable<string> EnumerateJunEchoSourceFiles()
            => Directory
                .EnumerateFiles(RepoLayout.JunEchoDirectory, "*.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file));

        private static bool IsBuildOutput(string file)
            => file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
               || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);

        private static string StripComments(string text)
        {
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal))
                {
                    lines[i] = string.Empty;
                }
            }

            return string.Join('\n', lines);
        }

        private static string ReadJunEcho(params string[] parts)
        {
            var path = Path.Combine(new[] { RepoLayout.JunEchoDirectory }.Concat(parts).ToArray());
            Assert.True(File.Exists(path), $"未找到源文件：{path}");
            return File.ReadAllText(path);
        }
    }

    // ---- 形状判定用的顶层替身：只关心构造签名，不参与生产登记 ----

    public sealed class NavFactoryParameterlessPage
    {
        public NavFactoryParameterlessPage()
        {
        }
    }

    public sealed class NavFactoryTwoViewModelPage
    {
        public NavFactoryTwoViewModelPage(NavTestViewModel first, NavTestViewModel second)
        {
            _ = first;
            _ = second;
        }
    }

    public sealed class NavPageWithLazyService
    {
        public NavPageWithLazyService(NavTestViewModel viewModel, Lazy<Uri> service)
        {
            _ = viewModel;
            _ = service;
        }
    }
}
