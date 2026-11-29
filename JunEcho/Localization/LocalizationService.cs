using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

using CommonModel.Settings;

using Microsoft.Windows.ApplicationModel.Resources;
using Microsoft.Windows.Globalization;

namespace JunEcho.Localization
{
    /// <summary>
    /// 基于 MRT Core 的本地化服务。
    /// <para>默认语言为 zh-CN；支持 zh-CN / en-US。系统语言按 Windows 语言优先级列表匹配，
    /// 匹配不到时回退到默认语言。</para>
    /// </summary>
    public sealed class LocalizationService : ILocalizationService
    {
        /// <summary>设置值：跟随系统。</summary>
        public const string SystemLanguage = "system";

        /// <summary>默认/中性语言；默认 resw 缺失键也回退到此语言。</summary>
        public const string DefaultLanguage = "zh-CN";

        private static readonly string[] SupportedLanguageTags = { "zh-CN", "en-US" };

        private static readonly (string Value, string DisplayKey)[] ChoiceDefinitions =
        {
            (SystemLanguage, "Language_System"),
            ("zh-CN", "Language_SimplifiedChinese"),
            ("en-US", "Language_English"),
        };

        private readonly IAppSettingsService _settings;

        private ResourceManager? _resourceManager;
        private ResourceContext? _resourceContext;
        private ResourceMap? _resourceMap;
        private ResourceLoader? _resourceLoader;
        private IReadOnlyList<LanguageChoice> _languageChoices;

        public LocalizationService(IAppSettingsService settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            CurrentLanguage = DefaultLanguage;
            _languageChoices = BuildChoices();
        }

        /// <inheritdoc />
        public string CurrentLanguage { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<LanguageChoice> LanguageChoices => _languageChoices;

        /// <inheritdoc />
        public void ApplyStartupLanguage()
        {
            var effective = Resolve(_settings.Language);
            CurrentLanguage = effective;

            try
            {
                // XAML 的 x:Uid 走应用默认资源上下文；必须在页面解析前设置。
                ApplicationLanguages.PrimaryLanguageOverride = effective;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[localization] PrimaryLanguageOverride 失败（{ex.GetType().Name}）：{ex.Message}");
            }

            try
            {
                _resourceManager ??= new ResourceManager();
                _resourceContext = _resourceManager.CreateResourceContext();
                _resourceContext.QualifierValues["Language"] = effective;
                _resourceMap = _resourceManager.MainResourceMap.GetSubtree("Resources");
                _resourceLoader = new ResourceLoader();
            }
            catch (Exception ex)
            {
                // 资源缺失不应阻断启动；代码文案退化为 key，便于诊断。
                Debug.WriteLine($"[localization] 资源加载失败（{ex.GetType().Name}）：{ex.Message}");
                _resourceManager = null;
                _resourceContext = null;
                _resourceMap = null;
                _resourceLoader = null;
            }

            _languageChoices = BuildChoices();
        }

        /// <inheritdoc />
        public string Get(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            try
            {
                if (_resourceMap is not null &&
                    _resourceContext is not null)
                {
                    if (_resourceMap.TryGetValue(key, _resourceContext) is { } candidate)
                    {
                        return candidate.ValueAsString;
                    }

                    // resw 中的点（x:Uid 的属性后缀）在 PRI 里会转为路径分隔符。
                    var path = key.Replace('.', '/');
                    if (!string.Equals(path, key, StringComparison.Ordinal) &&
                        _resourceMap.TryGetValue(path, _resourceContext) is { } pathCandidate)
                    {
                        return pathCandidate.ValueAsString;
                    }
                }

                if (_resourceLoader is not null)
                {
                    var value = _resourceLoader.GetString(key);
                    if (!string.IsNullOrEmpty(value))
                    {
                        return value;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[localization] 读取资源失败（{key}）：{ex.GetType().Name}：{ex.Message}");
            }

            return key;
        }

        /// <inheritdoc />
        public string Format(string key, params object[] args)
        {
            var template = Get(key);
            if (args is null || args.Length == 0)
            {
                return template;
            }

            try
            {
                return string.Format(GetCulture(), template, args);
            }
            catch (FormatException ex)
            {
                Debug.WriteLine($"[localization] 格式化失败（{key}）：{ex.Message}");
                return template;
            }
        }

        private IReadOnlyList<LanguageChoice> BuildChoices()
        {
            var choices = new List<LanguageChoice>(ChoiceDefinitions.Length);
            foreach (var (value, displayKey) in ChoiceDefinitions)
            {
                var displayName = Get(displayKey);
                if (string.Equals(displayName, displayKey, StringComparison.Ordinal))
                {
                    // 资源尚未加载时使用内置回退名，避免设置页出现 key。
                    displayName = GetFallbackDisplayName(value);
                }

                choices.Add(new LanguageChoice(value, displayName));
            }

            return choices;
        }

        private static string GetFallbackDisplayName(string value) => value switch
        {
            SystemLanguage => "跟随系统",
            "zh-CN" => "简体中文",
            "en-US" => "English",
            _ => value,
        };

        private static string Resolve(string? configured)
        {
            var configuredTag = NormalizeTag(configured);
            if (configuredTag is not null)
            {
                var direct = MatchSupported(configuredTag);
                if (direct is not null)
                {
                    return direct;
                }
            }

            foreach (var language in GetSystemLanguages())
            {
                var match = MatchSupported(language);
                if (match is not null)
                {
                    return match;
                }
            }

            return DefaultLanguage;
        }

        private static string? NormalizeTag(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                return null;
            }

            var normalized = tag.Trim().Replace('_', '-');
            return string.Equals(normalized, SystemLanguage, StringComparison.OrdinalIgnoreCase)
                ? null
                : normalized;
        }

        private static string? MatchSupported(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                return null;
            }

            var normalized = tag.Trim().Replace('_', '-');
            foreach (var supported in SupportedLanguageTags)
            {
                if (string.Equals(supported, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return supported;
                }
            }

            // 语言中性回退：zh-Hant/zh-TW → zh-CN，en-GB → en-US。
            var separator = normalized.IndexOf('-');
            var language = separator >= 0 ? normalized[..separator] : normalized;
            if (string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase))
            {
                return "zh-CN";
            }

            if (string.Equals(language, "en", StringComparison.OrdinalIgnoreCase))
            {
                return "en-US";
            }

            return null;
        }

        private static IReadOnlyList<string> GetSystemLanguages()
        {
            var languages = new List<string>();

            try
            {
                foreach (var language in ApplicationLanguages.Languages)
                {
                    if (!string.IsNullOrWhiteSpace(language))
                    {
                        languages.Add(language);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[localization] 读取系统语言失败（{ex.GetType().Name}）：{ex.Message}");
            }

            try
            {
                var current = CultureInfo.CurrentUICulture.Name;
                if (!string.IsNullOrWhiteSpace(current))
                {
                    languages.Add(current);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[localization] 读取 CurrentUICulture 失败（{ex.GetType().Name}）：{ex.Message}");
            }

            return languages;
        }

        private CultureInfo GetCulture()
        {
            try
            {
                return CultureInfo.GetCultureInfo(CurrentLanguage);
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }
    }
}
