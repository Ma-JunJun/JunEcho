using System;
using System.Collections.Generic;

using JunEcho.Services;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 静默决策的纯函数：只有显式标注为静默、且不是错误级别时才走静默通道。
    /// Error 永远不允许静默，避免成为"吞掉错误"的口子。
    /// </summary>
    public static class NoticePolicy
    {
        public static bool ShouldSilence(NoticeLevel level, bool silent)
            => silent && level != NoticeLevel.Error;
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
