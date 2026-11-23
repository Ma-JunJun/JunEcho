using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using CommonModel.Common.Enums;
using CommonModel.Theming;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 页面身份层（公共层）护栏：规范 id、旧别名、解析规则与主题键派生。
    /// 直接调用生产 API，不在测试里复制 id 表或解析规则。
    /// </summary>
    internal static class PageIdentityTests
    {
        private static readonly Regex IdPattern = new("^[a-z0-9-]+$", RegexOptions.Compiled);

        internal static void Register(TestRunner runner)
        {
            runner
                .Add("pages.identity", "PageIds.Validate 通过", ValidatePasses)
                .Add("pages.identity", "每个 PageTag 都有格式合法的规范 id", CanonicalIdsAreValid)
                .Add("pages.identity", "规范 id 与旧别名全局唯一", IdsAreUnique)
                .Add("pages.identity", "TryParse 接受规范 id、旧别名、大小写与首尾空白", TryParseAcceptsContract)
                .Add("pages.identity", "TryParse 拒绝空值、空白、未知值与非法字符", TryParseRejectsContract)
                .Add("pages.identity", "ThemeKeys.Page 由 PageIds.Get 派生", ThemeKeysFollowIds);
        }

        private static void ValidatePasses()
        {
            // 数据非法时生产层会抛异常；这里只需要它不抛。
            PageIds.Validate();
        }

        private static void CanonicalIdsAreValid()
        {
            var tags = Enum.GetValues<PageTag>();
            Assert.True(tags.Length > 0, "PageTag 没有成员，护栏失去意义。");

            foreach (var tag in tags)
            {
                var id = PageIds.Get(tag);
                Assert.False(string.IsNullOrWhiteSpace(id), $"PageTag.{tag} 没有规范 id。");
                Assert.Equal(id, id.Trim(), $"PageTag.{tag} 的规范 id 含首尾空白。");
                Assert.True(IdPattern.IsMatch(id), $"PageTag.{tag} 的规范 id「{id}」含非法字符。");
            }
        }

        private static void IdsAreUnique()
        {
            var seen = new Dictionary<string, PageTag>(StringComparer.OrdinalIgnoreCase);

            foreach (var tag in Enum.GetValues<PageTag>())
            {
                AddUnique(seen, PageIds.Get(tag), tag, "规范 id");

                foreach (var legacy in PageIds.GetLegacyIds(tag))
                {
                    AddUnique(seen, legacy, tag, "旧别名");
                }
            }

            Assert.True(seen.Count > 0, "没有扫描到任何页面 id。");
        }

        private static void AddUnique(
            IDictionary<string, PageTag> seen,
            string id,
            PageTag tag,
            string kind)
        {
            if (seen.TryGetValue(id, out var existing))
            {
                Assert.True(
                    false,
                    $"{kind}「{id}」在 PageTag.{existing} 与 PageTag.{tag} 之间冲突。");
            }

            seen.Add(id, tag);
        }

        private static void TryParseAcceptsContract()
        {
            foreach (var tag in Enum.GetValues<PageTag>())
            {
                var canonical = PageIds.Get(tag);

                Assert.True(PageIds.TryParse(canonical, out var parsed), $"规范 id「{canonical}」应被接受。");
                Assert.Equal(tag, parsed, $"规范 id「{canonical}」解析到了 {parsed}。");

                var noisy = "  " + canonical.ToUpperInvariant() + "  ";
                Assert.True(PageIds.TryParse(noisy, out parsed), $"大小写/空白变体「{noisy}」应被接受。");
                Assert.Equal(tag, parsed, $"大小写/空白变体「{noisy}」解析到了 {parsed}。");

                foreach (var legacy in PageIds.GetLegacyIds(tag))
                {
                    Assert.True(PageIds.TryParse(legacy, out parsed), $"旧别名「{legacy}」应被接受。");
                    Assert.Equal(tag, parsed, $"旧别名「{legacy}」解析到了 {parsed}。");

                    var legacyNoisy = "\t" + legacy.ToUpperInvariant() + " ";
                    Assert.True(PageIds.TryParse(legacyNoisy, out parsed), $"旧别名变体「{legacyNoisy}」应被接受。");
                    Assert.Equal(tag, parsed, $"旧别名变体「{legacyNoisy}」解析到了 {parsed}。");
                }
            }

            // 明确契约：话术页的规范 id 是 script，custom 是旧别名。
            Assert.Equal("script", PageIds.Get(PageTag.CUSTOM));
            Assert.True(
                PageIds.GetLegacyIds(PageTag.CUSTOM).Contains("custom", StringComparer.Ordinal),
                "PageTag.CUSTOM 的旧别名应包含 custom。");
        }

        private static void TryParseRejectsContract()
        {
            string?[] rejected =
            {
                null,
                string.Empty,
                " ",
                "\t\r\n",
                "unknown",
                "page.script",
                "em oji",
                "emoji!",
                "script.json",
            };

            foreach (var value in rejected)
            {
                Assert.False(
                    PageIds.TryParse(value, out var parsed),
                    $"「{value ?? "null"}」不应被解析为页面 id，实际得到 {parsed}。");
            }
        }

        private static void ThemeKeysFollowIds()
        {
            foreach (var tag in Enum.GetValues<PageTag>())
            {
                Assert.Equal("page." + PageIds.Get(tag), ThemeKeys.Page(tag));
            }
        }
    }
}
