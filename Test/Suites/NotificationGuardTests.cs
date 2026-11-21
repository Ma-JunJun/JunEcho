using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 提示迁移护栏（源码扫描）：
    /// 1) 页面 XAML 不得再绑定旧的 ResultMessage 转发类；
    /// 2) 所有页面提示统一走全局通知，页面不再保留 InfoBar 就地提示。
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
            var callSites = CountLegacyCallSites();
            Assert.Equal(0, callSites, $"仍有 {callSites} 处业务代码直接调用 ShowMessage。");
        }

        private static void NoLegacyForwarderBindings()
        {
            var violations = new List<string>();
            foreach (var file in EnumeratePageXaml())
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
            var leftovers = EnumerateInfoBarBlocks()
                .Select(item => Path.GetFileName(item.File))
                .Distinct()
                .ToList();

            Assert.True(
                leftovers.Count == 0,
                $"以下页面仍有 InfoBar 就地提示：{string.Join("、", leftovers)}");
        }

        private static int CountLegacyCallSites()
        {
            var junEcho = Path.Combine(FindRepositoryRoot() ?? string.Empty, "JunEcho");
            if (!Directory.Exists(junEcho))
            {
                return -1;
            }

            return Directory.GetFiles(junEcho, "*.cs", SearchOption.AllDirectories)
                .Sum(file => File.ReadAllLines(file).Count(line => line.Contains("ShowMessage(", StringComparison.Ordinal)));
        }

        private static IEnumerable<string> EnumeratePageXaml()
        {
            var views = Path.Combine(FindRepositoryRoot() ?? string.Empty, "JunEcho", "Views");
            return Directory.Exists(views)
                ? Directory.GetFiles(views, "*.xaml", SearchOption.AllDirectories)
                : Array.Empty<string>();
        }

        /// <summary>把每个 InfoBar 元素（含多行属性）切成独立文本块。</summary>
        private static IEnumerable<(string File, string Block)> EnumerateInfoBarBlocks()
        {
            foreach (var file in EnumeratePageXaml())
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

        private static string? FindRepositoryRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 8 && directory is not null; i++)
            {
                if (File.Exists(Path.Combine(directory.FullName, "JunEcho.slnx")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            return null;
        }
    }
}
