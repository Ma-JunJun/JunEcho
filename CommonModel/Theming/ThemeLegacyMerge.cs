using System;
using System.Collections.Generic;
using System.Linq;

using CommonModel.Common.Enums;

namespace CommonModel.Theming
{
    /// <summary>
    /// 加载期旧页面键归并。
    /// <para>
    /// 规则：把 <c>page.{旧 id}</c> 及其子键（如 <c>page.custom.preview</c>）迁移到规范键
    /// <c>page.{规范 id}</c>（如 <c>page.script</c>）。
    /// </para>
    /// <para>
    /// 冲突口径：同一作用域在旧键与规范键下同时存在时，以规范键为准；
    /// 规范键未覆盖的槽位/字段由旧键补齐后删除旧条目。
    /// 只改内存中的文档，不回写文件；对没有旧键的配置是空操作。
    /// </para>
    /// </summary>
    public static class ThemeLegacyMerge
    {
        /// <summary>
        /// 归并一套皮肤中的旧页面键，返回供上层记录诊断的说明文本。
        /// 没有发生归并时返回空集合。
        /// </summary>
        public static IReadOnlyList<string> MergeLegacyPageScopes(ThemeProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);

            var notes = new List<string>();

            foreach (var tag in Enum.GetValues<PageTag>())
            {
                var canonicalId = PageIds.Get(tag);
                foreach (var legacyId in PageIds.GetLegacyIds(tag))
                {
                    if (string.Equals(legacyId, canonicalId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var legacyPrefix = ThemeKeys.Page(legacyId);
                    var canonicalPrefix = ThemeKeys.Page(canonicalId);

                    MergeList(profile.Regions, legacyPrefix, canonicalPrefix, profile.Name, notes);
                    MergeList(profile.Controls, legacyPrefix, canonicalPrefix, profile.Name, notes);
                }
            }

            return notes;
        }

        private static void MergeList(
            List<ThemeScopeEntry> entries,
            string legacyPrefix,
            string canonicalPrefix,
            string profileName,
            List<string> notes)
        {
            var legacyEntries = entries
                .Where(entry => IsLegacyKey(entry.Key, legacyPrefix))
                .ToList();

            foreach (var legacy in legacyEntries)
            {
                var originalKey = legacy.Key;
                var suffix = originalKey.Length == legacyPrefix.Length
                    ? string.Empty
                    : originalKey[legacyPrefix.Length..];
                var canonicalKey = canonicalPrefix + suffix;

                var canonical = entries.FirstOrDefault(
                    entry => string.Equals(entry.Key, canonicalKey, StringComparison.OrdinalIgnoreCase));

                if (canonical is null)
                {
                    legacy.Key = canonicalKey;
                    notes.Add(
                        $"主题兼容归并：皮肤「{profileName}」的 {originalKey} 已改名为 {canonicalKey}。");
                    continue;
                }

                var conflicted = MergeMissing(canonical.Style, legacy.Style);
                entries.Remove(legacy);
                notes.Add(
                    $"主题兼容归并：皮肤「{profileName}」的 {originalKey} 已合并到 {canonicalKey}" +
                    (conflicted ? "（冲突字段以规范键为准）" : "（无冲突字段）") + "。");
            }
        }

        private static bool IsLegacyKey(string? key, string legacyPrefix)
        {
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            return string.Equals(key, legacyPrefix, StringComparison.OrdinalIgnoreCase) ||
                   key.StartsWith(legacyPrefix + ".", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 只把 <paramref name="source"/> 中目标未设置的字段补进目标；
        /// 返回是否出现两边都设置的冲突字段。
        /// </summary>
        private static bool MergeMissing(ThemeStyleOverride target, ThemeStyleOverride source)
        {
            var conflicted = false;

            foreach (var (slot, hex) in source.Colors)
            {
                if (target.Colors.ContainsKey(slot))
                {
                    conflicted = true;
                    continue;
                }

                target.Colors[slot] = hex;
            }

            if (target.Font is null)
            {
                target.Font = source.Font?.Clone();
            }
            else if (source.Font is not null)
            {
                conflicted = true;
            }

            conflicted |= Fill(() => target.CornerRadius, value => target.CornerRadius = value, source.CornerRadius);
            conflicted |= Fill(() => target.Opacity, value => target.Opacity = value, source.Opacity);
            conflicted |= Fill(
                () => target.BorderThickness,
                value => target.BorderThickness = value,
                source.BorderThickness);
            conflicted |= Fill(() => target.ItemHeight, value => target.ItemHeight = value, source.ItemHeight);
            conflicted |= Fill(
                () => target.ContentPadding,
                value => target.ContentPadding = value,
                source.ContentPadding);

            if (source.Extensions is not null)
            {
                target.Extensions ??= new Dictionary<string, System.Text.Json.JsonElement>();
                foreach (var (key, value) in source.Extensions)
                {
                    if (target.Extensions.ContainsKey(key))
                    {
                        conflicted = true;
                        continue;
                    }

                    target.Extensions[key] = value;
                }
            }

            return conflicted;
        }

        private static bool Fill(Func<double?> read, Action<double> write, double? source)
        {
            if (source is null)
            {
                return false;
            }

            if (read() is not null)
            {
                return true;
            }

            write(source.Value);
            return false;
        }
    }
}
