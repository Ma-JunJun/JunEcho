using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using CommonModel.Common.Navigation;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// S3a 工厂与护栏：构造形状判定、工厂创建归属、Frame 内容宿主唯一赋值点、
    /// 以及“登记校验器尚未接线”的显式约束。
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
                .Add("nav.factory", "无参构造判定为 Legacy 且不解析 VM", LegacyShapeDetected)
                .Add("nav.factory", "精确匹配 VM 参数判定为 ViewModelInjected", ModernShapeDetected)
                .Add("nav.factory", "服务与默认值参数不影响新式判定", ServiceAndDefaultParametersAccepted)
                .Add("nav.factory", "缺少或重复 VM 参数判定为 Invalid", ViewModelParameterCountInvalid)
                .Add("nav.factory", "不可解析参数、无构造或多个构造判定为 Invalid", ConstructorShapeInvalid);

            runner
                .Add("nav.guard", "PageFactory 使用 ActivatorUtilities，NavigationService 不直接创建页面", FactoryOwnsActivation)
                .Add("nav.guard", "frame.Content 赋值只允许出现在 FrameContentHost", FrameContentAssignedOnlyInHost)
                .Add("nav.guard", "S3a 不接线 PageRegistrar.Validate", RegistrarValidateHasNoCallSite)
                .Add("nav.guard", "NavigationService 不再出现 .Navigate(", NavigationServiceDoesNotCallNavigate)
                .Add("nav.guard", "ScriptPage 改为构造注入且页级 Detach 不碰 VM", ScriptPageMigratedToConstructorInjection);
        }

        private static void LegacyShapeDetected()
        {
            var plan = PageFactoryPlan.Create(
                typeof(NavFactoryLegacyPage),
                typeof(NavTestViewModel),
                _ => false);

            Assert.True(plan.IsLegacy, $"无参构造应判定为 Legacy，实际 {plan.Kind}：{plan.Describe()}");
            Assert.Equal(PageCtorShapeKind.Legacy, plan.Kind);
            Assert.Equal(-1, plan.ViewModelParameterIndex, "Legacy 页面不应有 VM 参数位置。");
            Assert.NotNull(plan.Constructor, "Legacy 页面应记录唯一 public 构造。");
            Assert.Equal(0, plan.Violations.Count);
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

        private static void NavigationServiceDoesNotCallNavigate()
        {
            var navigation = ReadJunEcho("Services", "Impl", "NavigationService.cs");
            Assert.False(
                navigation.Contains(".Navigate(", StringComparison.Ordinal),
                "NavigationService 必须走 PageNavigator，不得再直接调用 Frame.Navigate。");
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
                page.Contains("ThemeScope.Attach", StringComparison.Ordinal),
                "ScriptPage 应在构造期挂载主题作用域。");
            Assert.False(
                page.Contains("ViewModel.Detach()", StringComparison.Ordinal),
                "页级 Detach 不得调用 ViewModel.Detach，VM 退订只由导航器负责。");
        }

        private static void RegistrarValidateHasNoCallSite()
        {
            var offenders = EnumerateJunEchoSourceFiles()
                .Where(file => !string.Equals(
                    Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'),
                    "Navigation/PageRegistrar.cs",
                    StringComparison.Ordinal))
                .Where(file => StripComments(File.ReadAllText(file))
                    .Contains("PageRegistrar.Validate", StringComparison.Ordinal))
                .Select(file => Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'))
                .ToArray();

            Assert.Equal(0, offenders.Length, $"S3a 不得接线 PageRegistrar.Validate，发现调用点：{string.Join("、", offenders)}");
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

    public sealed class NavFactoryLegacyPage
    {
        public NavFactoryLegacyPage()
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
}
