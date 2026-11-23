using System;

namespace CommonModel.Common.Enums
{
    /// <summary>
    /// 为 <see cref="PageTag"/> 成员登记稳定的页面 id。
    /// <para>规范 id 用于持久化键（如主题的 <c>page.&lt;id&gt;</c>），必须匹配 <c>[a-z0-9-]</c> 且不含点。</para>
    /// <para><see cref="LegacyIds"/> 仅用于读取旧配置；新写入一律使用规范 id。</para>
    /// <para>本属性只表达身份，不承载标题、图标、排序或页面类型等展示/UI 信息。</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class PageIdAttribute : Attribute
    {
        /// <param name="id">规范页面 id。</param>
        /// <param name="legacyIds">可选的旧 id 别名，读取时兼容。</param>
        public PageIdAttribute(string id, params string[] legacyIds)
        {
            Id = id;
            LegacyIds = legacyIds;
        }

        /// <summary>规范页面 id。</summary>
        public string Id { get; }

        /// <summary>旧 id 别名；没有别名时为空数组。</summary>
        public string[] LegacyIds { get; }
    }
}
