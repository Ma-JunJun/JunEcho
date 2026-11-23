using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;

namespace CommonModel.Common.Enums
{
    /// <summary>
    /// <see cref="PageTag"/> 的稳定身份注册表。
    /// <para>规范 id 与旧别名都来自成员上的 <see cref="PageIdAttribute"/>；不从枚举名推导。</para>
    /// <para>首次访问时校验：每个成员恰好一个 id、规范 id 与别名全局唯一、id 仅含 <c>[a-z0-9-]</c>。
    /// 校验失败抛 <see cref="InvalidOperationException"/>，不静默跳过。</para>
    /// <para>本类不包含标题、图标、排序或页面类型；这些属于 UI 层登记表。</para>
    /// </summary>
    public static class PageIds
    {
        private static readonly Lazy<PageIdCatalog> _catalog = new(
            BuildCatalog,
            LazyThreadSafetyMode.ExecutionAndPublication);

        /// <summary>取得规范页面 id，例如 <c>script</c>。</summary>
        /// <exception cref="InvalidOperationException">该成员未登记或登记数据非法。</exception>
        public static string Get(PageTag tag)
        {
            if (!_catalog.Value.ByTag.TryGetValue(tag, out var metadata))
                throw new InvalidOperationException($"PageTag.{tag} 没有登记页面 id。");

            return metadata.Id;
        }

        /// <summary>取得旧 id 别名；没有别名时返回空集合。</summary>
        public static IReadOnlyList<string> GetLegacyIds(PageTag tag)
        {
            if (!_catalog.Value.ByTag.TryGetValue(tag, out var metadata))
                throw new InvalidOperationException($"PageTag.{tag} 没有登记页面 id。");

            return metadata.LegacyIds;
        }

        /// <summary>
        /// 解析规范 id 或旧别名（大小写不敏感，忽略首尾空白）。
        /// </summary>
        public static bool TryParse(string? value, out PageTag tag)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                tag = default;
                return false;
            }

            return _catalog.Value.ByAnyId.TryGetValue(value.Trim(), out tag);
        }

        /// <summary>
        /// 强制触发并完成校验；数据非法时抛 <see cref="InvalidOperationException"/>。
        /// 建议在应用启动时调用一次。
        /// </summary>
        public static void Validate() => _ = _catalog.Value;

        private static PageIdCatalog BuildCatalog()
        {
            var byTag = new Dictionary<PageTag, PageIdMetadata>();
            var byAnyId = new Dictionary<string, PageTag>(StringComparer.OrdinalIgnoreCase);

            foreach (var field in typeof(PageTag).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.IsLiteral || field.FieldType != typeof(PageTag))
                    continue;

                var tag = (PageTag)field.GetValue(null)!;
                var attribute = field.GetCustomAttribute<PageIdAttribute>(inherit: false)
                    ?? throw new InvalidOperationException(
                        $"PageTag.{field.Name} 缺少 PageIdAttribute。");

                var id = ValidateId(attribute.Id, field.Name, "规范 id");
                var legacyIds = new List<string>();
                var seenAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var legacyId in attribute.LegacyIds)
                {
                    var alias = ValidateId(legacyId, field.Name, "旧 id");

                    if (string.Equals(alias, id, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(
                            $"PageTag.{field.Name} 的旧 id '{alias}' 与规范 id 相同。");

                    if (!seenAliases.Add(alias))
                        throw new InvalidOperationException(
                            $"PageTag.{field.Name} 的旧 id '{alias}' 重复。");

                    Register(byAnyId, alias, tag, field.Name);
                    legacyIds.Add(alias);
                }

                if (!byTag.TryAdd(
                        tag,
                        new PageIdMetadata(tag, field.Name, id, legacyIds.AsReadOnly())))
                {
                    throw new InvalidOperationException(
                        $"PageTag 存在重复值，成员 PageTag.{field.Name} 无法登记。");
                }

                Register(byAnyId, id, tag, field.Name);
            }

            return new PageIdCatalog(byTag, byAnyId);
        }

        private static void Register(
            Dictionary<string, PageTag> byAnyId,
            string id,
            PageTag tag,
            string memberName)
        {
            if (byAnyId.TryGetValue(id, out var existing))
            {
                throw new InvalidOperationException(
                    $"页面 id '{id}' 在 PageTag.{memberName} 与 PageTag.{existing} 之间冲突。");
            }

            byAnyId.Add(id, tag);
        }

        private static string ValidateId(string? id, string memberName, string kind)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidOperationException($"PageTag.{memberName} 的{kind}不能为空。");

            if (id.Length != id.Trim().Length || !IsValidId(id))
            {
                throw new InvalidOperationException(
                    $"PageTag.{memberName} 的{kind} '{id}' 非法；只允许小写字母、数字和连字符，且不含点。");
            }

            return id;
        }

        private static bool IsValidId(string id)
        {
            foreach (var ch in id)
            {
                if (ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')
                    continue;

                return false;
            }

            return id.Length > 0;
        }

        private sealed record PageIdMetadata(
            PageTag Tag,
            string MemberName,
            string Id,
            IReadOnlyList<string> LegacyIds);

        private sealed record PageIdCatalog(
            IReadOnlyDictionary<PageTag, PageIdMetadata> ByTag,
            IReadOnlyDictionary<string, PageTag> ByAnyId);
    }
}
