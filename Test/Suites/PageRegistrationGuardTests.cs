using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using CommonModel.Common.Enums;
using CommonModel.Entities.Navigation;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 页面登记与导航回退迹象护栏。
    /// <para>
    /// <c>PageCatalog</c> 持有 WinUI 的 <c>Page</c> 类型，控制台测试台无法链接执行，
    /// 因此这里只做源码结构校验；运行期语义由 <c>PageCatalog.Validate()</c> 在启动时保证。
    /// 所有扫描先断言文件数/规则数，命中必须为 0。
    /// </para>
    /// </summary>
    internal static class PageRegistrationGuardTests
    {
        private static readonly Regex CatalogEntryPattern = new(
            @"new\(\s*PageTag\.(?<tag>[A-Za-z0-9_]+)\s*,\s*""(?<title>[^""]*)""",
            RegexOptions.Compiled);

        private static readonly Regex IconArmPattern = new(
            @"NavigationIcon\.(?<name>[A-Za-z0-9_]+)\s*=>",
            RegexOptions.Compiled);

        private static readonly Regex WildcardArmPattern = new(
            @"(?:_|default)\s*=>",
            RegexOptions.Compiled);

        internal static void Register(TestRunner runner)
        {
            runner
                .Add(
                    "pages.guard",
                    "（源码结构）PageCatalog 登记覆盖全部 PageTag 且每项恰好一次",
                    CatalogCoversEveryTagExactlyOnce)
                .Add(
                    "pages.guard",
                    "（源码结构）PageCatalog 每个登记项标题非空",
                    CatalogTitlesAreNotEmpty)
                .Add(
                    "pages.guard",
                    "MainPageVM / NavigationService 不再含页面标题、路由 id 与页面类型字面量",
                    NoPageLiteralsInNavigationCode)
                .Add(
                    "pages.guard",
                    "导航项与路由都由 PageCatalog 查表派生",
                    NavigationUsesCatalog)
                .Add(
                    "pages.guard",
                    "NavigationConverters 无图标兜底且枚举映射完整",
                    IconConverterHasNoFallback);
        }

        private static void CatalogCoversEveryTagExactlyOnce()
        {
            var text = ReadSource("Navigation", "PageCatalog.cs");
            var matches = CatalogEntryPattern.Matches(text);
            Assert.True(matches.Count > 0, "PageCatalog 未扫描到任何登记项，护栏无法生效。");

            var expected = Enum.GetNames<PageTag>();
            Assert.True(expected.Length > 0, "PageTag 没有成员，护栏失去意义。");

            var counts = matches
                .Select(m => m.Groups["tag"].Value)
                .GroupBy(name => name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

            foreach (var tag in expected)
            {
                Assert.True(counts.TryGetValue(tag, out var count), $"PageTag.{tag} 未在 PageCatalog 登记。");
                Assert.Equal(1, count, $"PageTag.{tag} 在 PageCatalog 登记了 {count} 次，必须恰好一次。");
            }

            var extras = counts.Keys.Except(expected, StringComparer.Ordinal).ToList();
            Assert.True(
                extras.Count == 0,
                $"PageCatalog 含未定义的 PageTag：{string.Join("、", extras)}。");
        }

        private static void CatalogTitlesAreNotEmpty()
        {
            var text = ReadSource("Navigation", "PageCatalog.cs");
            var matches = CatalogEntryPattern.Matches(text);
            Assert.True(matches.Count > 0, "PageCatalog 未扫描到任何登记项，护栏无法生效。");

            foreach (Match match in matches)
            {
                var tag = match.Groups["tag"].Value;
                var title = match.Groups["title"].Value;
                Assert.False(
                    string.IsNullOrWhiteSpace(title),
                    $"PageTag.{tag} 的标题为空；标题只能来自 PageCatalog。");
            }
        }

        private static void NoPageLiteralsInNavigationCode()
        {
            var files = new[]
            {
                SourcePath("ViewModel", "Pages", "MainPageVM.cs"),
                SourcePath("Services", "Impl", "NavigationService.cs"),
            };
            Assert.True(files.All(File.Exists), "未找到 MainPageVM 或 NavigationService，护栏无法生效。");

            string[] forbidden =
            {
                "\"话术\"",
                "\"表情\"",
                "\"设置\"",
                "\"custom\"",
                "\"emoji\"",
                "\"settings\"",
                "typeof(ScriptPage)",
                "typeof(EmojiPage)",
                "typeof(SettingsPage)",
            };
            Assert.True(forbidden.Length > 0, "禁用规则为空，护栏无法生效。");

            var hits = new List<string>();
            foreach (var file in files)
            {
                var name = Path.GetFileName(file);
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    foreach (var token in forbidden)
                    {
                        if (lines[i].Contains(token, StringComparison.Ordinal))
                        {
                            hits.Add($"{name}:{i + 1}「{token}」");
                        }
                    }
                }
            }

            Assert.True(
                hits.Count == 0,
                $"导航代码重新出现页面字面量：{string.Join("、", hits)}。标题/路由/类型只能来自 PageCatalog。");
        }

        private static void NavigationUsesCatalog()
        {
            var mainVm = ReadSource("ViewModel", "Pages", "MainPageVM.cs");
            var navigation = ReadSource("Services", "Impl", "NavigationService.cs");

            Assert.True(
                mainVm.Contains("PageCatalog.NavigationItems", StringComparison.Ordinal),
                "MainPageVM 必须从 PageCatalog.NavigationItems 派生导航项。");
            Assert.True(
                navigation.Contains("PageCatalog.TryGet", StringComparison.Ordinal),
                "NavigationService 必须通过 PageCatalog.TryGet 解析页面。");
        }

        private static void IconConverterHasNoFallback()
        {
            var text = ReadSource("Converters", "NavigationConverters.cs");

            var wildcard = WildcardArmPattern.Match(text);
            Assert.False(
                wildcard.Success,
                $"图标转换器存在兜底分支「{wildcard.Value.Trim()}」；未知图标必须编译期失败而不是静默回退。");

            var arms = IconArmPattern.Matches(text)
                .Select(m => m.Groups["name"].Value)
                .ToList();
            Assert.True(arms.Count > 0, "未扫描到任何 NavigationIcon 映射臂，护栏无法生效。");

            foreach (var icon in Enum.GetNames<NavigationIcon>())
            {
                var count = arms.Count(name => string.Equals(name, icon, StringComparison.Ordinal));
                Assert.Equal(1, count, $"NavigationIcon.{icon} 的映射臂数量为 {count}，必须恰好一条。");
            }

            Assert.Equal(arms.Count, Enum.GetValues<NavigationIcon>().Length, "映射臂数量应与 NavigationIcon 成员数一致。");
        }

        private static string ReadSource(params string[] parts)
        {
            var path = SourcePath(parts);
            Assert.True(File.Exists(path), $"未找到源文件：{path}");
            var text = File.ReadAllText(path);
            Assert.False(string.IsNullOrWhiteSpace(text), $"源文件为空：{path}");
            return text;
        }

        private static string SourcePath(params string[] parts)
        {
            var segments = new[] { RepoLayout.JunEchoDirectory }.Concat(parts).ToArray();
            return Path.Combine(segments);
        }
    }
}
