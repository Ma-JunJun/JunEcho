using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 提示迁移护栏（源码扫描）：
    /// 1) 页面 XAML 不得再绑定旧的 ResultMessage 转发类；
    /// 2) 页面保留的 InfoBar 只能绑定页面自己的就地提示状态，不得指向全局通知状态。
    /// </summary>
    internal static class NotificationGuardTests
    {
        private static readonly Regex BindingPattern = new(@"\{(?:x:Bind|Binding)\s+([^},]+)", RegexOptions.Compiled);

        private static readonly string[] ForbiddenGlobalTokens =
        {
            "Notification", "NoticeQueue", "NoticeHandle", "Silent", "NoticeSnapshot"
        };

        internal static void Register(TestRunner runner)
        {
            runner
                .Add("notify.guard", "业务代码不再直接调用旧 ShowMessage", NoLegacyShowMessageCallSites)
                .Add("notify.guard", "页面 XAML 不绑定 MessageInfo / ResultMessage", NoLegacyForwarderBindings)
                .Add("notify.guard", "InfoBar 只绑定页面就地提示状态", InfoBarBindsPageLocalState);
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

        private static void InfoBarBindsPageLocalState()
        {
            var problems = new List<string>();
            var blocks = EnumerateInfoBarBlocks().ToList();
            Assert.True(blocks.Count > 0, "未扫描到任何 InfoBar，护栏会失去意义。");

            foreach (var (file, block) in blocks)
            {
                var name = Path.GetFileName(file);

                if (!block.Contains("IsOpen=", StringComparison.Ordinal))
                {
                    problems.Add($"{name}: InfoBar 缺少 IsOpen 绑定");
                }

                foreach (Match match in BindingPattern.Matches(block))
                {
                    var target = match.Groups[1].Value.Trim();
                    if (!target.StartsWith("ViewModel.", StringComparison.Ordinal))
                    {
                        problems.Add($"{name}: 绑定目标「{target}」不是页面自己的 ViewModel 状态");
                    }

                    foreach (var token in ForbiddenGlobalTokens)
                    {
                        if (target.Contains(token, StringComparison.OrdinalIgnoreCase))
                        {
                            problems.Add($"{name}: 绑定目标「{target}」指向全局通知状态");
                        }
                    }
                }
            }

            Assert.True(problems.Count == 0, string.Join("；", problems));
        }

        private static int CountLegacyCallSites()
        {
            var junEcho = Path.Combine(FindRepositoryRoot() ?? string.Empty, "JunEcho");
            if (!Directory.Exists(junEcho))
            {
                return -1;
            }

            return Directory.GetFiles(junEcho, "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.EndsWith("ResultMessage.cs", StringComparison.OrdinalIgnoreCase))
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
