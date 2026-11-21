using System;
using System.Collections.Generic;

using JunEcho.Services;

namespace JunEcho.Services.Impl
{
    /// <summary>通知的走向：上屏呈现，或只进静默账本。</summary>
    public enum NoticeRoute
    {
        /// <summary>进入可见队列。</summary>
        Visible,

        /// <summary>只进静默账本，不上屏。</summary>
        Silent,
    }

    /// <summary>
    /// 静默决策的纯函数：Error 永远可见，避免成为"吞掉错误"的口子；
    /// 其余级别按调用方显式给出的静默标志决定。
    /// </summary>
    public static class NoticePolicy
    {
        public static NoticeRoute Route(NoticeRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return Route(request.Level, request.Silent);
        }

        /// <summary>兼容旧调用点。</summary>
        public static bool ShouldSilence(NoticeLevel level, bool silent)
            => Route(level, silent) == NoticeRoute.Silent;

        private static NoticeRoute Route(NoticeLevel level, bool silent)
            => level == NoticeLevel.Error || !silent ? NoticeRoute.Visible : NoticeRoute.Silent;
    }

    /// <summary>
    /// 静默事件的账本：有界、可快照，不依赖 UI。
    /// 与可见队列完全隔离，因此不会影响容量、顺序与避让计算。
    /// </summary>
    internal sealed class SilentNoticeLedger
    {
        public const int Capacity = 200;

        private readonly List<NoticeRequest> _items = new();
        private readonly object _lock = new();

        public int Count
        {
            get
            {
                lock (_lock)
                {
                    return _items.Count;
                }
            }
        }

        public void Add(NoticeRequest request)
        {
            lock (_lock)
            {
                _items.Add(request);
                if (_items.Count > Capacity)
                {
                    _items.RemoveAt(0);
                }
            }
        }

        public IReadOnlyList<NoticeRequest> Snapshot()
        {
            lock (_lock)
            {
                return _items.ToArray();
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _items.Clear();
            }
        }
    }
}
