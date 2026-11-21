using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 通知通道护栏（源码扫描）。面向用户的通知只允许走全局通知窗口；
    /// 页面内提示控件、消息模型转发壳、只服务提示的可见性状态都不得回退。
    ///
    /// 明确允许、不在拦截范围内：
    /// - 需要用户确认或选择的 ContentDialog / 文件与目录选择器；
    /// - 输入过程中的行内校验提示；
    /// - 空状态引导；
    /// - 未保存标记（IsDirty）；
    /// - 路径展示（如 LastExportPathText）。
    ///
    /// 扫描纪律：排除 bin/obj；扫描文件数或规则数为 0 直接判红；命中 0 才通过。
    /// 路径统一取自 RepoLayout（Test.csproj 的 MSBuild 元数据）。
    /// </summary>
    internal static class NotificationGuardTests
    {
        /// <summary>页面 XAML 中禁止出现的提示控件与提示状态痕迹。</summary>
        private static readonly string[] XamlForbiddenTokens =
        {
            "InfoBar",
            "TeachingTip",
            "MessageInfo",
            "ResultMessage",
            "IsNoticeOpen",
            "InlineNotice",
            "NoticeTitle",
            "NoticeMessage",
            "NoticeSeverity",
            "IsMessageOpen",
            "MessageTitle",
            "MessageContent",
            "MessageSeverity",
            "IsAdsorptionWarningOpen",
            "FontStatus",
        };

        /// <summary>页面代码（Views + ViewModel）中禁止出现的页面内提示通道。</summary>
        private static readonly string[] PageCodeForbiddenTokens =
        {
            "InfoBar",
            "TeachingTip",
            "MessageInfo",
            "ResultMessage",
            "ShowMessage(",
            "ShowMessageDialog",
            "MessageBox",
            "IsNoticeOpen",
            "InlineNotice",
            "NoticeTitle",
            "NoticeMessage",
            "NoticeSeverity",
            "IsMessageOpen",
            "MessageTitle",
            "MessageContent",
            "MessageSeverity",
            "IsAdsorptionWarningOpen",
            "FontStatus",
        };

        internal static void Register(TestRunner runner)
        {
            runner
                .Add(
                    "notify.guard",
                    "页面 XAML 不得出现页面内提示控件或提示状态（InfoBar/TeachingTip/Notice·Message 绑定）",
                    XamlHasNoInlineNoticeChannel)
                .Add(
                    "notify.guard",
                    "页面代码不得出现页面内提示通道（InfoBar/MessageInfo/ResultMessage/ShowMessage/IsNoticeOpen 等）",
                    PageCodeHasNoInlineNoticeChannel)
                .Add(
                    "notify.guard",
                    "业务代码不再直接调用旧 ShowMessage",
                    NoLegacyShowMessageCallSites);
        }

        private static void XamlHasNoInlineNoticeChannel()
        {
            var files = EnumerateFiles(RepoLayout.PageXamlDirectory, "*.xaml");
            AssertScanCoverage(files, "页面 XAML");
            AssertRulesPresent(XamlForbiddenTokens, "页面 XAML");

            var hits = FindHits(files, XamlForbiddenTokens);
            Assert.True(
                hits.Count == 0,
                BuildFailure("页面 XAML", hits, XamlForbiddenTokens));
        }

        private static void PageCodeHasNoInlineNoticeChannel()
        {
            var files = EnumerateFiles(RepoLayout.PageXamlDirectory, "*.cs")
                .Concat(EnumerateFiles(RepoLayout.ViewModelDirectory, "*.cs"))
                .ToList();
            AssertScanCoverage(files, "页面代码（Views + ViewModel）");
            AssertRulesPresent(PageCodeForbiddenTokens, "页面代码");

            var hits = FindHits(files, PageCodeForbiddenTokens);
            Assert.True(
                hits.Count == 0,
                BuildFailure("页面代码", hits, PageCodeForbiddenTokens));
        }

        private static void NoLegacyShowMessageCallSites()
        {
            var files = EnumerateFiles(RepoLayout.JunEchoDirectory, "*.cs");
            AssertScanCoverage(files, "业务代码");

            var callSites = files.Sum(file =>
                File.ReadAllLines(file).Count(line => line.Contains("ShowMessage(", StringComparison.Ordinal)));

            Assert.Equal(0, callSites, $"仍有 {callSites} 处业务代码直接调用 ShowMessage。");
        }

        private static List<string> EnumerateFiles(string directory, string pattern)
        {
            return Directory.Exists(directory)
                ? Directory.GetFiles(directory, pattern, SearchOption.AllDirectories)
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

        /// <summary>扫描目录/文件为空时必须判红，避免路径变化后护栏空跑。</summary>
        private static void AssertScanCoverage(IReadOnlyCollection<string> files, string scope)
        {
            Assert.True(files.Count > 0, $"{scope} 未扫描到任何文件，护栏无法生效。");
        }

        /// <summary>规则列表为空同样说明护栏配置失效，必须判红。</summary>
        private static void AssertRulesPresent(IReadOnlyCollection<string> tokens, string scope)
        {
            Assert.True(tokens.Count > 0, $"{scope} 的禁用规则为空，护栏无法生效。");
        }

        private static List<string> FindHits(IEnumerable<string> files, IEnumerable<string> tokens)
        {
            var hits = new List<string>();
            var rules = tokens.ToArray();
            foreach (var file in files)
            {
                var name = Path.GetFileName(file);
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    foreach (var token in rules)
                    {
                        if (lines[i].Contains(token, StringComparison.Ordinal))
                        {
                            hits.Add($"{name}:{i + 1}「{token}」");
                        }
                    }
                }
            }

            return hits;
        }

        private static string BuildFailure(
            string scope,
            IReadOnlyCollection<string> hits,
            IReadOnlyCollection<string> tokens)
        {
            return $"{scope} 出现页面内提示通道痕迹：{string.Join("、", hits)}。" +
                   $"拦截规则：{string.Join("、", tokens)}。" +
                   "允许保留：确认/选择对话框、输入行内校验、空状态引导、未保存标记、路径展示。" +
                   "扫描排除 bin/obj；命中必须为 0。";
        }
    }
}
