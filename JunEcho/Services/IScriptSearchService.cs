using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace JunEcho.Services
{
    /// <summary>命中类型：连续包含优先于分散包含。</summary>
    public enum ScriptMatchKind
    {
        /// <summary>关键词原样出现在话术中。</summary>
        Contiguous = 0,

        /// <summary>关键词的字按顺序出现，但不必相连。</summary>
        Scattered = 1,
    }

    /// <summary>一条话术检索结果。</summary>
    /// <param name="ChatId">话术 ID（外壳可用于去重/统计，不参与展示）。</param>
    /// <param name="Text">话术正文（外壳上屏用）。</param>
    /// <param name="PageId">所属脚本页 ID（可为空）。</param>
    /// <param name="PageName">所属脚本页名称（外壳可用于标注来源）。</param>
    /// <param name="MatchKind">命中类型。</param>
    /// <param name="MatchedIndices">命中字符在 <paramref name="Text"/> 中的下标，升序；连续命中为一段连续区间。</param>
    public sealed record ScriptSearchHit(
        string ChatId,
        string Text,
        string? PageId,
        string? PageName,
        ScriptMatchKind MatchKind,
        IReadOnlyList<int> MatchedIndices);

    /// <summary>一次检索的完整结果。</summary>
    /// <param name="Query">实际参与匹配的关键词（已去首尾空白），供调用方判断结果是否过期。</param>
    /// <param name="Hits">已排序并截断的候选。</param>
    /// <param name="HasMore">两个档位合计命中量超过返回条数时为 true。</param>
    public sealed record ScriptSearchResult(
        string Query,
        IReadOnlyList<ScriptSearchHit> Hits,
        bool HasMore);

    /// <summary>供"超级输入框"浮窗使用的话术检索能力（只读）。</summary>
    public interface IScriptSearchService
    {
        /// <summary>
        /// 话术数据变化通知：索引被标记失效后触发（新增/修改/删除话术，或检测到数据文件变化）。
        /// <para>在后台线程触发，订阅方自行切回 UI 线程；事件只在索引已失效后发出，不持有订阅方逻辑。</para>
        /// <para>同一批写操作会合并为一次通知；订阅方抛出的异常会被吞掉，不影响写操作。</para>
        /// <para>触发后仅代表"缓存已过期"，不保证索引已重建；订阅方重新查询即可。</para>
        /// </summary>
        event EventHandler? Changed;

        /// <summary>
        /// 预热索引：把首次建索引的开销提前到浮窗打开时。
        /// 取消只影响等待，重建本身会继续跑完。
        /// </summary>
        Task WarmupAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 检索话术。空/空白关键词返回空集；结果按"连续命中 → 分散命中"排序，
        /// 同档内短文本优先。
        /// </summary>
        /// <param name="query">用户当前输入。</param>
        /// <param name="limit">返回条数上限，内部夹取到 1..50。</param>
        ValueTask<ScriptSearchResult> QueryAsync(
            string? query,
            int limit = 5,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 兼容旧调用：只返回候选列表。新代码请用 <see cref="QueryAsync"/>，
        /// 以便同时拿到回显与 <c>HasMore</c>。
        /// </summary>
        Task<IReadOnlyList<ScriptSearchHit>> SearchAsync(
            string? query,
            int limit = 5,
            CancellationToken cancellationToken = default);

        /// <summary>标记索引失效，下次检索时重建（写入话术库后由 ScriptService 调用）。</summary>
        void Invalidate();
    }
}
