using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace JunEcho.Services
{
    /// <summary>本机已安装的一个字体族（FamilyName 用于设置，DisplayName 用于界面）。</summary>
    public sealed record FontFamilyInfo(string FamilyName, string DisplayName);

    /// <summary>字体目录快照。LoadTime 为实际枚举耗时，IsFallback 表示枚举失败后的内置回退列表。</summary>
    public sealed record FontCatalogInfo(
        IReadOnlyList<FontFamilyInfo> Families,
        TimeSpan LoadTime,
        bool IsFallback);

    /// <summary>
    /// 字体目录的薄接口。实现属于平台相关能力（DirectWrite），
    /// 设置页只依赖本接口，便于以后替换实现。
    /// </summary>
    public interface IFontCatalogService
    {
        /// <summary>获取系统字体目录；首次枚举后缓存，后续调用直接返回缓存。</summary>
        Task<FontCatalogInfo> GetFontsAsync(CancellationToken cancellationToken = default);
    }
}
