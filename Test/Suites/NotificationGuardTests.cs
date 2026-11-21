using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 提示迁移护栏（源码扫描）：
    /// 1) 业务代码不得再调用旧的 ShowMessage；
    /// 2) 页面 XAML 不得再绑定旧的 MessageInfo / ResultMessage 转发类；
    /// 3) 页面不再保留 InfoBar 就地提示。
    /// 路径统一取自 RepoLayout（Test.csproj 的 MSBuild 元数据），不在用例里拼目录。
    /// </summary>
    internal static class NotificationGuardTests
    {
        internal static void Register(TestRunner runner)
        {
            runner
                .Add("notify.guard", "业务代码不再直接调用旧 ShowMessage", NoLegacyShowMessageCallSites)
                .Add("notify.guard", "页面 XAML 不绑定 MessageInfo / ResultMessage", NoLegacyForwarderBindings)
                .Add("notify.guard", "页面不再保留 InfoBar 就地提示", NoPageInfoBar);
        }

        private static void NoLegacyShowMessageCallSites()
        {
            var files = EnumerateSourceFiles();
            Assert.True(files.Count > 0, $"未在 {RepoLayout.JunEchoDirectory} 扫描到源文件，护栏无法生效。");

            var callSites = files.Sum(file =>
                File.ReadAllLines(file).Count(line => line.Contains("ShowMessage(", StringComparison.Ordinal)));

            Assert.Equal(0, callSites, $"仍有 {callSites} 处业务代码直接调用 ShowMessage。");
        }

        private static void NoLegacyForwarderBindings()
        {
            var files = EnumeratePageXaml();
            Assert.True(files.Count > 0, $"未在 {RepoLayout.PageXamlDirectory} 扫描到页面 XAML，护栏无法生效。");

            var violations = new List<string>();
            foreach (var file in files)
            {
                var name = Path.GetFileName(file);
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains("MessageInfo", StringComparison.Ordinal)
                        || lines[i].Contains("ResultMessage", StringComparison.Ordinal))
                    {
                        violations.Add($"{name}:{i + 1}");
                    }
                }
            }

            Assert.True(
                violations.Count == 0,
                $"以下位置仍在绑定旧转发类：{string.Join("、", violations)}");
        }

        private static void NoPageInfoBar()
        {
            var files = EnumeratePageXaml();
            Assert.True(files.Count > 0, $"未在 {RepoLayout.PageXamlDirectory} 扫描到页面 XAML，护栏无法生效。");

            var leftovers = EnumerateInfoBarBlocks(files)
                .Select(item => Path.GetFileName(item.File))
                .Distinct()
                .ToList();

            Assert.True(
                leftovers.Count == 0,
                $"以下页面仍有 InfoBar 就地提示：{string.Join("、", leftovers)}");
        }

        /// <summary>只扫生产源文件，排除构建产物，避免 obj 下生成的 XAML 代码造成误判。</summary>
        private static List<string> EnumerateSourceFiles()
        {
            return Directory.Exists(RepoLayout.JunEchoDirectory)
                ? Directory.GetFiles(RepoLayout.JunEchoDirectory, "*.cs", SearchOption.AllDirectories)
                    .Where(file => !IsBuildOutput(file))
                    .ToList()
                : new List<string>();
        }

        private static List<string> EnumeratePageXaml()
        {
            return Directory.Exists(RepoLayout.PageXamlDirectory)
                ? Directory.GetFiles(RepoLayout.PageXamlDirectory, "*.xaml", SearchOption.AllDirectories)
                    .Where(file => !IsBuildOutput(file))
                    .ToList()
                : new List<string>();
        }

        private static bool IsBuildOutput(string path)
        {
            var separator = Path.DirectorySeparatorChar;
            return path.Contains($"{separator}obj{separator}", StringComparison.OrdinalIgnoreCase)
                   || path.Contains($"{separator}bin{separator}", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>把每个 InfoBar 元素（含多行属性）切成独立文本块。</summary>
        private static IEnumerable<(string File, string Block)> EnumerateInfoBarBlocks(IEnumerable<string> files)
        {
            foreach (var file in files)
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    if (!lines[i].TrimStart().StartsWith("<InfoBar", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var builder = new System.Text.StringBuilder();
                    for (var j = i; j < lines.Length; j++)
                    {
                        builder.AppendLine(lines[j]);
                        if (lines[j].Contains("/>", StringComparison.Ordinal)
                            || lines[j].Contains("</InfoBar>", StringComparison.Ordinal))
                        {
                            i = j;
                            break;
                        }
                    }

                    yield return (file, builder.ToString());
                }
            }
        }
    }
}
