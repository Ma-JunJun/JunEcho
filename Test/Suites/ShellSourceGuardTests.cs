using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 外壳源码护栏：扫描纯文本，防止服务定位器回流，并锁定外壳的创建方式与 XAML 结构。
    /// </summary>
    internal static class ShellSourceGuardTests
    {
        /// <summary>允许继续使用服务定位器的文件（仅主题引擎需要从静态入口取当前容器），相对 JunEcho 目录；新增即失败。</summary>
        private static readonly string[] LocatorAllowlist =
        {
            "Theming/ThemeScope.cs",
        };

        internal static void Register(TestRunner runner)
        {
            runner
                .Add("shell.guard", "BaseWindow 不再内嵌 MainPage，改由 MainHost 承载", BaseWindowXamlIsHosted)
                .Add("shell.guard", "外壳与主页面不再回查容器", ShellHasNoServiceLocator)
                .Add("shell.guard", "服务定位器仅存在于白名单文件", LocatorOnlyInAllowlist)
                .Add("shell.guard", "外壳窗口只由容器创建", WindowCreatedFromContainer)
                .Add("shell.guard", "容器启动开启 ValidateOnBuild / ValidateScopes", ContainerValidationEnabled)
                .Add("shell.guard", "PageFactory 不得使用 GetService(type) 回退", PageFactoryHasNoGetService);
        }

        private static void BaseWindowXamlIsHosted()
        {
            var xaml = Read("Views/Base/BaseWindow.xaml");

            Assert.False(xaml.Contains("<view:MainPage", StringComparison.Ordinal), "BaseWindow.xaml 仍内嵌 MainPage。");
            Assert.False(xaml.Contains("xmlns:view=", StringComparison.Ordinal), "BaseWindow.xaml 仍声明 view: 命名空间。");
            Assert.True(xaml.Contains("x:Name=\"MainHost\"", StringComparison.Ordinal), "BaseWindow.xaml 缺少 x:Name=\"MainHost\"。");
        }

        private static void ShellHasNoServiceLocator()
        {
            foreach (var relative in new[] { "Views/Base/BaseWindow.xaml.cs", "Views/Pages/MainPage.xaml.cs" })
            {
                var text = Read(relative);
                Assert.False(ContainsLocator(text), $"{relative} 仍在使用 App.Current.Services。");
            }
        }

        private static void LocatorOnlyInAllowlist()
        {
            var offenders = new List<string>();

            foreach (var file in EnumerateSourceFiles())
            {
                if (!ContainsLocator(StripComments(File.ReadAllText(file))))
                {
                    continue;
                }

                var relative = Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/');
                if (!LocatorAllowlist.Contains(relative, StringComparer.OrdinalIgnoreCase))
                {
                    offenders.Add(relative);
                }
            }

            Assert.True(
                offenders.Count == 0,
                $"服务定位器出现在白名单之外：{string.Join("、", offenders)}");
        }

        private static void WindowCreatedFromContainer()
        {
            var app = Read("App.xaml.cs");
            Assert.True(app.Contains("AddTransient<BaseWindow>()", StringComparison.Ordinal), "App 未把 BaseWindow 交给容器注册。");
            Assert.True(app.Contains("GetRequiredService<BaseWindow>()", StringComparison.Ordinal), "App 未从容器解析 BaseWindow。");

            var offenders = new List<string>();
            foreach (var file in EnumerateSourceFiles())
            {
                if (File.ReadAllText(file).Contains("new BaseWindow(", StringComparison.Ordinal))
                {
                    offenders.Add(Path.GetRelativePath(RepoLayout.JunEchoDirectory, file).Replace('\\', '/'));
                }
            }

            Assert.True(offenders.Count == 0, $"仍有直接 new BaseWindow：{string.Join("、", offenders)}");
        }

        private static void ContainerValidationEnabled()
        {
            var app = Read("App.xaml.cs");
            Assert.True(
                app.Contains("ValidateOnBuild = true", StringComparison.Ordinal),
                "App.xaml.cs 未开启 ValidateOnBuild。");
            Assert.True(
                app.Contains("ValidateScopes = true", StringComparison.Ordinal),
                "App.xaml.cs 未开启 ValidateScopes。");
        }

        private static void PageFactoryHasNoGetService()
        {
            var path = Path.Combine(
                RepoLayout.JunEchoDirectory,
                "Navigation",
                "PageFactory.cs");
            var text = File.ReadAllText(path);
            Assert.False(
                text.Contains("GetService(", StringComparison.Ordinal),
                "PageFactory.cs 仍存在 GetService(type) 回退。");
        }

        /// <summary>枚举外壳源码；测试内的说明文字不会参与扫描，因此不需要排除 Test 工程。</summary>
        private static IEnumerable<string> EnumerateSourceFiles()
            => Directory
                .EnumerateFiles(RepoLayout.JunEchoDirectory, "*.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file));

        private static bool IsBuildOutput(string file)
            => file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
               || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);

        /// <summary>去掉整行注释，避免迁移说明里引用旧写法时被误判。</summary>
        private static string StripComments(string text)
        {
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var trimmed = lines[i].TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    lines[i] = string.Empty;
                }
            }

            return string.Join('\n', lines);
        }

        private static bool ContainsLocator(string text)
            => text.Contains("App.Current.Services", StringComparison.Ordinal)
               || text.Contains("App.Current?.Services", StringComparison.Ordinal);

        private static string Read(string relativePath)
            => File.ReadAllText(Path.Combine(
                RepoLayout.JunEchoDirectory,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }
}
