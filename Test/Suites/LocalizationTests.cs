using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using CommonModel.Settings;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 本地化基础设施护栏：语言设置的归一化/落盘，以及 resw 键完整性和 XAML x:Uid 覆盖。
    /// </summary>
    internal static class LocalizationTests
    {
        private static readonly string[] RequiredKeys =
        {
            "Nav_Script",
            "Nav_Emoji",
            "Nav_Settings",
            "Language_System",
            "Language_SimplifiedChinese",
            "Language_English",
            "SettingsPage_LanguageHeader.Text",
            "SettingsPage_LanguageDescription.Text",
            "SettingsPage_LanguageRestartHint.Text",
        };

        internal static void Register(TestRunner runner)
        {
            runner
                .Add("localization.settings", "语言默认 system", LanguageDefaultsToSystem)
                .Add("localization.settings", "SetLanguage 立即落盘并规范化为 BCP-47", SetLanguagePersistsNormalizedTag)
                .Add("localization.settings", "非法语言回落 system", InvalidLanguageFallsBackToSystem)
                .Add("localization.settings", "SetLanguage 触发 Language 变更通知", SetLanguageRaisesChanged)
                .Add("localization.settings", "Reload 比较 Language 并通知", ReloadDetectsLanguageChange)
                .Add("localization.resw", "各语言 resw 键集合一致", ResourceKeysMatchAcrossLanguages)
                .Add("localization.resw", "默认 resw 包含基础键", DefaultResourceContainsRequiredKeys)
                .Add("localization.resw", "XAML x:Uid 在 resw 中有对应键", XamlUidsHaveResources)
                .Add("localization.resw", "XAML 中文字面量都带 x:Uid", XamlLiteralsHaveUid)
                .Add("localization.resw", "代码引用的资源键存在", CodeResourceKeysExist)
                .Add("localization.resw", "服务层本地化键存在", ServiceErrorKeysExist);
        }

        private static void LanguageDefaultsToSystem()
        {
            WithTempSettings(path =>
            {
                using var service = new JsonAppSettingsService(path);
                Assert.Equal(AppSettingsDocument.SystemLanguage, service.Language, "语言默认值必须是 system。");
            });
        }

        private static void SetLanguagePersistsNormalizedTag()
        {
            WithTempSettings(path =>
            {
                using var service = new JsonAppSettingsService(path);
                Assert.True(service.SetLanguage("zh_cn"), "首次设置为 zh_cn 应视为变更。");
                Assert.Equal("zh-CN", service.Language, "下划线标签应归一化为 zh-CN。");
                Assert.True(File.Exists(path), "语言设置必须立即落盘。");

                using var reloaded = new JsonAppSettingsService(path);
                Assert.Equal("zh-CN", reloaded.Language, "重新加载应看到已保存的语言。");
            });
        }

        private static void InvalidLanguageFallsBackToSystem()
        {
            WithTempSettings(path =>
            {
                using var service = new JsonAppSettingsService(path);
                service.SetLanguage("en-US");
                Assert.True(service.SetLanguage("not a language"), "非法值应回落为 system 并视为变更。");
                Assert.Equal(AppSettingsDocument.SystemLanguage, service.Language, "非法语言必须回落 system。");
            });
        }

        private static void SetLanguageRaisesChanged()
        {
            WithTempSettings(path =>
            {
                using var service = new JsonAppSettingsService(path);
                string? changedKey = null;
                service.Changed += (_, args) => changedKey = args.Key;

                Assert.True(service.SetLanguage("en-US"), "语言变更应返回 true。");
                Assert.Equal(AppSettingsKeys.Language, changedKey, "语言变更必须触发 Language 通知。");
            });
        }

        private static void ReloadDetectsLanguageChange()
        {
            WithTempSettings(path =>
            {
                using var reader = new JsonAppSettingsService(path);
                using var writer = new JsonAppSettingsService(path);

                Assert.True(writer.SetLanguage("en-US"), "写入方应成功保存语言。");

                var changedKeys = new List<string>();
                reader.Changed += (_, args) => changedKeys.AddRange(args.Keys);
                reader.Reload();

                Assert.True(changedKeys.Contains(AppSettingsKeys.Language), "Reload 必须检测到 Language 变化。");
                Assert.Equal("en-US", reader.Language, "Reload 后应读到新语言。");
            });
        }

        private static void ResourceKeysMatchAcrossLanguages()
        {
            var zh = LoadResourceKeys("zh-CN");
            var en = LoadResourceKeys("en-US");

            Assert.SequenceEqual(
                zh.OrderBy(key => key, StringComparer.Ordinal),
                en.OrderBy(key => key, StringComparer.Ordinal),
                "zh-CN 与 en-US 的 resw 键集合必须一致；新增语言时先补默认语言键。");
        }

        private static void DefaultResourceContainsRequiredKeys()
        {
            var zh = LoadResourceKeys("zh-CN");
            foreach (var key in RequiredKeys)
            {
                Assert.True(zh.Contains(key), $"默认 resw 缺少基础键：{key}");
            }
        }

        private static void XamlUidsHaveResources()
        {
            var path = Path.Combine(RepoLayout.PageXamlDirectory, "Base", "SettingsPage.xaml");
            var xaml = File.ReadAllText(path);
            var uids = Regex.Matches(xaml, "x:Uid=\"(?<uid>[^\"]+)\"")
                .Select(match => match.Groups["uid"].Value)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            Assert.True(uids.Length > 0, "SettingsPage.xaml 应至少包含本阶段新增的 x:Uid。");

            var zh = LoadResourceKeys("zh-CN");
            foreach (var uid in uids)
            {
                Assert.True(
                    zh.Any(key => key.StartsWith(uid + ".", StringComparison.Ordinal)),
                    $"x:Uid=\"{uid}\" 在默认 resw 中没有对应的属性键。");
            }
        }

        private static void XamlLiteralsHaveUid()
        {
            var paths = new[]
            {
                Path.Combine(RepoLayout.PageXamlDirectory, "Base", "SettingsPage.xaml"),
                Path.Combine(RepoLayout.PageXamlDirectory, "Base", "SuperInputWindow.xaml"),
                Path.Combine(RepoLayout.PageXamlDirectory, "Base", "NotificationWindow.xaml"),
                Path.Combine(RepoLayout.PageXamlDirectory, "Pages", "ScriptPage.xaml"),
                Path.Combine(RepoLayout.PageXamlDirectory, "Pages", "EmojiPage.xaml"),
            };

            foreach (var path in paths)
            {
                var document = XDocument.Load(path);
                var xNamespace = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");

                foreach (var element in document.Descendants())
                {
                    var hasChinese = element.Attributes().Any(attribute => ContainsChinese(attribute.Value)) ||
                                     element.Nodes().OfType<XText>().Any(text => ContainsChinese(text.Value));
                    if (!hasChinese)
                    {
                        continue;
                    }

                    Assert.True(
                        element.Attribute(xNamespace + "Uid") is not null,
                        $"{Path.GetFileName(path)} <{element.Name.LocalName}> 含中文字面量但没有 x:Uid。");
                }
            }
        }

        private static void CodeResourceKeysExist()
        {
            var zh = LoadResourceKeys("zh-CN");

            // 扫描全部界面代码而不是维护文件白名单：新增页面/服务只要用本地化服务取键，
            // 就会被纳入校验，避免漏扫某一文件后错误键悄悄进入发布包。
            var files = Directory.EnumerateFiles(RepoLayout.JunEchoDirectory, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                               !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

            foreach (var file in files)
            {
                var text = File.ReadAllText(file);
                foreach (Match match in Regex.Matches(text, "_?localization\\.(?:Get|Format)\\(\"(?<key>[^\"]+)\""))
                {
                    var key = match.Groups["key"].Value;
                    Assert.True(zh.Contains(key), $"{Path.GetFileName(file)} 引用了不存在的资源键：{key}");
                }
            }
        }

        private static void ServiceErrorKeysExist()
        {
            var zh = LoadResourceKeys("zh-CN");
            var files = Directory.EnumerateFiles(RepoLayout.CommonModelDirectory, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                               !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

            foreach (var file in files)
            {
                var text = File.ReadAllText(file);
                foreach (Match match in Regex.Matches(text, "WithLocalization\\(\"(?<key>[^\"]+)\""))
                {
                    var key = match.Groups["key"].Value;
                    Assert.True(zh.Contains(key), $"{Path.GetFileName(file)} 引用了不存在的服务层资源键：{key}");
                }
            }
        }

        private static bool ContainsChinese(string value)
            => value.Any(character => character >= '\u4e00' && character <= '\u9fff');

        private static HashSet<string> LoadResourceKeys(string language)
        {
            var path = Path.Combine(RepoLayout.JunEchoDirectory, "Strings", language, "Resources.resw");
            Assert.True(File.Exists(path), $"未找到资源文件：{path}");

            var document = XDocument.Load(path);
            return document
                .Descendants("data")
                .Select(element => (string?)element.Attribute("name"))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!)
                .ToHashSet(StringComparer.Ordinal);
        }

        private static void WithTempSettings(Action<string> body)
        {
            var directory = Path.Combine(Path.GetTempPath(), $"junecho-language-{Guid.NewGuid():N}");
            var path = Path.Combine(directory, "app-settings.json");
            try
            {
                body(path);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
        }
    }
}
