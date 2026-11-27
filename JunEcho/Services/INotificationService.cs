using System;
using System.Collections.Generic;

namespace JunEcho.Services
{
    /// <summary>提示级别。</summary>
    public enum NoticeLevel
    {
        Info,
        Success,
        Warning,
        Error
    }

    /// <summary>相同去重键命中时的处理方式。</summary>
    public enum DedupeMode
    {
        /// <summary>原位更新内容，重复次数加一，重置计时。</summary>
        Merge,

        /// <summary>同位替换内容，重复次数归为一，重置计时。</summary>
        Replace
    }

    /// <summary>
    /// 一条提示的请求。去重键必须由调用方显式给出，禁止从标题或正文派生。
    /// <para>
    /// <see cref="Silent"/> 为真时只进服务的静默账本，不占可见队列的容量、不计时、不参与布局，
    /// 仅用于"不必给用户看但仍要走通知通道"的事件。Error 级别不允许静默：传了也会被强制呈现。
    /// </para>
    /// </summary>
    public sealed record NoticeRequest(
        NoticeLevel Level,
        string Message,
        string? Title = null,
        string? DedupeKey = null,
        DedupeMode DedupeMode = DedupeMode.Merge,
        TimeSpan? Duration = null,
        string? Scope = null,
        bool Silent = false);

    /// <summary>单条提示的句柄。窗口关闭即触发 <see cref="Closed"/>。</summary>
    public sealed class NoticeHandle
    {
        private EventHandler? _closed;

        internal NoticeHandle(long id)
        {
            Id = id;
        }

        public long Id { get; }

        public bool IsClosed { get; private set; }

        public event EventHandler? Closed
        {
            add
            {
                if (IsClosed)
                {
                    value?.Invoke(this, EventArgs.Empty);
                    return;
                }

                _closed += value;
            }
            remove => _closed -= value;
        }

        /// <summary>收起这条提示；已关闭时无副作用。</summary>
        public void Dismiss()
        {
            DismissRequested?.Invoke(this, EventArgs.Empty);
        }

        internal event EventHandler? DismissRequested;

        internal void MarkClosed()
        {
            if (IsClosed)
            {
                return;
            }

            IsClosed = true;
            _closed?.Invoke(this, EventArgs.Empty);
            _closed = null;
            DismissRequested = null;
        }
    }

    /// <summary>
    /// 统一通知服务。任意线程可调用，内部切回 UI 线程执行。
    /// </summary>
    public interface INotificationService
    {
        NoticeHandle Show(NoticeRequest request);

        NoticeHandle Show(NoticeLevel level, string message, string? title = null);

        void DismissAll();

        /// <summary>
        /// 进程退出前收尾：停止计时、收起全部条目、关闭承载窗口并解绑事件；此后到达的请求随后在 UI 线程关闭。
        /// <para>可在任意线程调用，重复调用无副作用。</para>
        /// </summary>
        void Shutdown();

        /// <summary>
        /// 静默事件（<see cref="NoticeRequest.Silent"/>）的观测出口，供将来接日志/统计。
        /// 在 UI 线程触发；当前不做任何记录行为的实现。
        /// </summary>
        event EventHandler<NoticeRequest>? SilentNotified;

        /// <summary>最近的静默事件快照（有界，最新在后）。</summary>
        IReadOnlyList<NoticeRequest> SilentSnapshot { get; }

        /// <summary>
        /// 排除区（DIP）：通知与这些矩形相交时整体避让。
        /// 传 null 或空集合表示清空；调用方在浮窗隐藏时必须清空，否则通知会被永久顶高。
        /// </summary>
        void SetExclusions(IReadOnlyList<Impl.NoticeRect>? exclusions);
    }
}
