using System;
using System.Collections.Generic;

using JunEcho.Services;

namespace JunEcho.Services.Impl
{
    /// <summary>队列中的一条提示（可跨次更新，因此为可变对象）。</summary>
    internal sealed class NoticeItem
    {
        public required long Id { get; init; }

        public required long Sequence { get; init; }

        /// <summary>合并时允许被更高严重级别升级，位置与序号保持不变。</summary>
        public NoticeLevel Level { get; set; }

        public string? Title { get; set; }

        public required string Message { get; set; }

        public string? DedupeKey { get; init; }

        public string? Scope { get; init; }

        public int RepeatCount { get; set; } = 1;

        public TimeSpan Duration { get; set; }

        public DateTimeOffset ExpiresAt { get; set; }

        public bool IsAggregate { get; set; }

        public int AggregateCount { get; set; }

        public bool IsError => Level == NoticeLevel.Error;
    }

    /// <summary>
    /// 提示的排队、去重、折叠与到期逻辑。纯逻辑，不引用任何 UI 类型，
    /// 时钟由外部注入，便于测试台断言。
    /// 可见顺序只追加、不重排：序号单调递增，已有条目的位置永不变化。
    /// </summary>
    internal sealed class NotificationQueue
    {
        public const int MaxVisibleNormal = 3;
        public const int MaxVisibleError = 3;
        public const int MaxTotal = 20;
        public const string ErrorAggregateKey = "error.aggregate";

        private readonly Func<DateTimeOffset> _clock;
        private readonly List<NoticeItem> _items = new();
        private long _nextId = 1;
        private long _nextSequence = 1;
        private DateTimeOffset? _pausedAt;

        public NotificationQueue(Func<DateTimeOffset>? clock = null)
        {
            _clock = clock ?? (() => DateTimeOffset.UtcNow);
        }

        public IReadOnlyList<NoticeItem> Items => _items;

        public bool IsEmpty => _items.Count == 0;

        public static TimeSpan DefaultDuration(NoticeLevel level)
        {
            return level switch
            {
                NoticeLevel.Error => TimeSpan.FromSeconds(8),
                NoticeLevel.Warning => TimeSpan.FromSeconds(5),
                _ => TimeSpan.FromSeconds(3)
            };
        }

        /// <summary>入队或就地更新；返回受影响条目。条目 Id 可由调用方预先分配。</summary>
        public NoticeItem Enqueue(NoticeRequest request, long? id = null)
        {
            var now = _clock();
            var duration = request.Duration ?? DefaultDuration(request.Level);

            // 去重：键完全相等才合并，不做任何从标题/正文的派生。
            if (!string.IsNullOrWhiteSpace(request.DedupeKey))
            {
                foreach (var existing in _items)
                {
                    if (!string.Equals(existing.DedupeKey, request.DedupeKey, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    // 级别只升不降；时长必须按"生效后的级别"取默认值，
                    // 否则 Error 条目被 Warning 请求合并后会变成 5 秒。显式 Duration 优先。
                    var effectiveLevel = (int)request.Level > (int)existing.Level
                        ? request.Level
                        : existing.Level;
                    var effectiveDuration = request.Duration ?? DefaultDuration(effectiveLevel);

                    existing.Title = request.Title;
                    existing.Message = request.Message;
                    existing.Level = effectiveLevel;
                    existing.Duration = effectiveDuration;
                    existing.ExpiresAt = now + effectiveDuration;

                    if (request.DedupeMode == DedupeMode.Merge)
                    {
                        existing.RepeatCount++;
                    }
                    else
                    {
                        existing.RepeatCount = 1;
                    }

                    return existing;
                }
            }

            // 错误满额后并入固定聚合条，绝不静默丢弃。
            if (request.Level == NoticeLevel.Error && CountErrors() >= MaxVisibleError)
            {
                return FoldErrorIntoAggregate(now);
            }

            if (request.Level != NoticeLevel.Error && CountNormal() >= MaxVisibleNormal)
            {
                EvictOldestNormal();
            }

            var item = new NoticeItem
            {
                Id = id ?? _nextId++,
                Level = request.Level,
                Sequence = _nextSequence++,
                Title = request.Title,
                Message = request.Message,
                DedupeKey = request.DedupeKey,
                Scope = request.Scope,
                Duration = duration,
                ExpiresAt = now + duration
            };

            _items.Add(item);
            TrimToLimit();
            return item;
        }

        /// <summary>到期清理；返回是否有变化。暂停期间不清理（恢复时统一顺延）。</summary>
        public bool Expire()
        {
            if (_pausedAt is not null)
            {
                return false;
            }

            var now = _clock();
            var removed = _items.RemoveAll(item => item.ExpiresAt <= now) > 0;
            return removed;
        }

        public bool Dismiss(long id)
        {
            return _items.RemoveAll(item => item.Id == id) > 0;
        }

        public bool DismissAll()
        {
            if (_items.Count == 0)
            {
                return false;
            }

            _items.Clear();
            return true;
        }

        /// <summary>鼠标悬停时暂停计时；恢复时把所有到期时间顺延暂停时长。</summary>
        public void SetPaused(bool paused)
        {
            var now = _clock();
            if (paused)
            {
                _pausedAt ??= now;
                return;
            }

            if (_pausedAt is not { } pausedAt)
            {
                return;
            }

            var delta = now - pausedAt;
            _pausedAt = null;
            foreach (var item in _items)
            {
                item.ExpiresAt += delta;
            }
        }

        private int CountNormal()
        {
            var count = 0;
            foreach (var item in _items)
            {
                if (!item.IsError)
                {
                    count++;
                }
            }

            return count;
        }

        private int CountErrors()
        {
            var count = 0;
            foreach (var item in _items)
            {
                if (item.IsError && !item.IsAggregate)
                {
                    count++;
                }
            }

            return count;
        }

        private void EvictOldestNormal()
        {
            for (var i = 0; i < _items.Count; i++)
            {
                if (!_items[i].IsError)
                {
                    _items.RemoveAt(i);
                    return;
                }
            }
        }

        private NoticeItem FoldErrorIntoAggregate(DateTimeOffset now)
        {
            foreach (var item in _items)
            {
                if (item.IsAggregate)
                {
                    item.AggregateCount++;
                    item.ExpiresAt = now + item.Duration;
                    return item;
                }
            }

            var aggregate = new NoticeItem
            {
                Id = _nextId++,
                Level = NoticeLevel.Error,
                Sequence = _nextSequence++,
                Message = string.Empty,
                DedupeKey = ErrorAggregateKey,
                Duration = DefaultDuration(NoticeLevel.Error),
                ExpiresAt = now + DefaultDuration(NoticeLevel.Error),
                IsAggregate = true,
                AggregateCount = 1
            };

            _items.Add(aggregate);
            TrimToLimit();
            return aggregate;
        }

        private void TrimToLimit()
        {
            while (_items.Count > MaxTotal)
            {
                var removed = false;
                for (var i = 0; i < _items.Count; i++)
                {
                    if (!_items[i].IsError)
                    {
                        _items.RemoveAt(i);
                        removed = true;
                        break;
                    }
                }

                if (removed)
                {
                    continue;
                }

                // 全是错误时折进聚合条，计数不丢。
                var victim = -1;
                for (var i = 0; i < _items.Count; i++)
                {
                    if (!_items[i].IsAggregate)
                    {
                        victim = i;
                        break;
                    }
                }

                if (victim < 0)
                {
                    break;
                }

                _items.RemoveAt(victim);
                FoldErrorIntoAggregate(_clock());
            }
        }
    }
}
