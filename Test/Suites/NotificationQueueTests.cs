using System;
using System.Collections.Generic;
using System.Linq;

using JunEcho.Services;
using JunEcho.Services.Impl;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>可手动推进的时钟，供到期/悬停顺延用例使用。</summary>
    internal sealed class FakeClock
    {
        public DateTimeOffset Now { get; private set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan delta) => Now += delta;

        public void AdvanceSeconds(double seconds) => Advance(TimeSpan.FromSeconds(seconds));
    }

    /// <summary>通知队列：淘汰顺序、错误保护、聚合计数、去重与计时。</summary>
    internal static class NotificationQueueTests
    {
        internal static void Register(TestRunner runner)
        {
            runner
                .Add("notify.queue", "普通消息超过 3 条时淘汰最旧", NormalOverflowEvictsOldest)
                .Add("notify.queue", "普通消息不会挤掉错误", NormalNeverEvictsError)
                .Add("notify.queue", "第 4 条错误并入聚合条且计数递增", FourthErrorFoldsIntoAggregate)
                .Add("notify.queue", "错误总量不丢失（3 条实体 + 聚合计数）", NoErrorIsLostSilently)
                .Add("notify.queue", "总上限常量为 20 但实际可达上限为 7", EffectiveCapacityIsSeven)
                .Add("notify.queue", "序号单调只追加，合并不改变位置", SequenceIsAppendOnly)
                .Add("notify.queue", "全量关闭后为空", DismissAllClearsEverything)
                .Add("notify.dedupe", "Merge：更新内容、计数加一、重置计时", MergeUpdatesAndCounts)
                .Add("notify.dedupe", "Replace：同位替换、计数归一、重置计时", ReplaceKeepsPositionAndResetsCount)
                .Add("notify.dedupe", "去重键不从标题派生", DedupeKeyIsNotDerivedFromTitle)
                .Add("notify.dedupe", "Merge 的到期时间跟随新请求时长", MergeUsesNewDuration)
                .Add("notify.dedupe", "同键警告升错误：升级级别、位置不变、时长按错误", MergeUpgradesWarningToError)
                .Add("notify.dedupe", "同键升级不受旧显式时长影响，按错误默认 8 秒", MergeUpgradeUsesErrorDefaultDuration)
                .Add("notify.dedupe", "同键错误变警告：不降级且时长仍为错误级别", MergeDoesNotDowngradeError)
                .Add("notify.dedupe", "同键不降级时显式 Duration 优先", MergeDowngradeHonorsExplicitDuration)
                .Add("notify.timer", "默认时长：信息/成功 3s、警告 5s、错误 8s", DefaultDurations)
                .Add("notify.timer", "按 3/5/8 秒先后到期", ExpiryOrder)
                .Add("notify.timer", "手动关闭后不再参与到期清理", DismissCancelsExpiry)
                .Add("notify.timer", "自定义时长覆盖默认值", CustomDuration)
                .Add("notify.timer", "悬停暂停期间不应到期（期望行为）", PauseShouldFreezeExpiry)
                .Add("notify.timer", "恢复后按暂停时长顺延", ResumeExtendsExpiry)
                .Add("notify.timer", "暂停跨过多个到期点后恢复，按剩余时间到期（含错误）", PauseAcrossMultipleExpiries)
                .Add("notify.timer", "暂停会顺延包括错误在内的所有条目", PauseExtendsErrorsToo);
        }

        // ---------------------------------------------------------------- queue

        private static void NormalOverflowEvictsOldest()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "第1条"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "第2条"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "第3条"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "第4条"));

            Assert.Equal(3, queue.Items.Count);
            Assert.SequenceEqual(new[] { "第2条", "第3条", "第4条" }, queue.Items.Select(i => i.Message));
            Assert.SequenceEqual(new long[] { 2, 3, 4 }, queue.Items.Select(i => i.Sequence));
        }

        private static void NormalNeverEvictsError()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E1"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E2"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E3"));

            for (var i = 1; i <= 5; i++)
            {
                queue.Enqueue(new NoticeRequest(NoticeLevel.Success, $"S{i}"));
            }

            Assert.Equal(3, queue.Items.Count(i => i.IsError && !i.IsAggregate));
            Assert.SequenceEqual(new[] { "E1", "E2", "E3" }, queue.Items.Where(i => i.IsError).Select(i => i.Message));
            Assert.Equal(3, queue.Items.Count(i => !i.IsError));
            Assert.Equal(6, queue.Items.Count);
        }

        private static void FourthErrorFoldsIntoAggregate()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            for (var i = 1; i <= 3; i++)
            {
                queue.Enqueue(new NoticeRequest(NoticeLevel.Error, $"E{i}"));
            }

            Assert.Equal(3, queue.Items.Count);

            var aggregate = queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E4"));
            Assert.True(aggregate.IsAggregate, "第 4 条错误应产生聚合条。");
            Assert.Equal(NotificationQueue.ErrorAggregateKey, aggregate.DedupeKey);
            Assert.Equal(1, aggregate.AggregateCount);
            Assert.Equal(4, queue.Items.Count);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E5"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E6"));

            Assert.Equal(1, queue.Items.Count(i => i.IsAggregate), "聚合条只应存在一条。");
            Assert.Equal(3, queue.Items.Count(i => i.IsError && !i.IsAggregate));
            Assert.Equal(3, queue.Items.Single(i => i.IsAggregate).AggregateCount);
        }

        private static void NoErrorIsLostSilently()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            const int totalErrors = 12;
            for (var i = 0; i < totalErrors; i++)
            {
                queue.Enqueue(new NoticeRequest(NoticeLevel.Error, $"E{i}"));
            }

            for (var i = 0; i < 10; i++)
            {
                queue.Enqueue(new NoticeRequest(NoticeLevel.Success, $"S{i}"));
            }

            var individual = queue.Items.Count(i => i.IsError && !i.IsAggregate);
            var aggregated = queue.Items.Single(i => i.IsAggregate).AggregateCount;
            Assert.Equal(totalErrors, individual + aggregated);
        }

        private static void EffectiveCapacityIsSeven()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            for (var i = 0; i < 30; i++)
            {
                queue.Enqueue(new NoticeRequest(i % 2 == 0 ? NoticeLevel.Success : NoticeLevel.Error, $"M{i}"));
            }

            Assert.Equal(20, NotificationQueue.MaxTotal);
            Assert.Equal(7, queue.Items.Count, "3 普通 + 3 错误 + 1 聚合，总上限 20 实际不可达。");
        }

        private static void SequenceIsAppendOnly()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "A", DedupeKey: "a"));
            var second = queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "B", DedupeKey: "b"));
            var secondSequence = second.Sequence;

            clock.AdvanceSeconds(1);
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "A2", DedupeKey: "a", DedupeMode: DedupeMode.Merge));

            Assert.SequenceEqual(new[] { "A2", "B" }, queue.Items.Select(i => i.Message));
            Assert.Equal(secondSequence, queue.Items[1].Sequence, "合并不应改变其他条目位置。");

            var third = queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "C", DedupeKey: "c"));
            Assert.True(third.Sequence > secondSequence, "新条目序号必须递增。");
        }

        private static void DismissAllClearsEverything()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "S"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E"));

            Assert.True(queue.DismissAll());
            Assert.True(queue.IsEmpty);
            Assert.False(queue.DismissAll(), "已为空时再关闭应返回 false。");
        }

        // --------------------------------------------------------------- dedupe

        private static void MergeUpdatesAndCounts()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "旧内容", "旧标题", DedupeKey: "k"));
            clock.AdvanceSeconds(1);
            var merged = queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "新内容", "新标题", DedupeKey: "k"));

            Assert.Equal(1, queue.Items.Count);
            Assert.Equal("新内容", merged.Message);
            Assert.Equal("新标题", merged.Title);
            Assert.Equal(2, merged.RepeatCount);
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(3), merged.ExpiresAt, "合并应重置计时。");
        }

        private static void ReplaceKeepsPositionAndResetsCount()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "A", DedupeKey: "a"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "B", DedupeKey: "b"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "A2", DedupeKey: "a", DedupeMode: DedupeMode.Merge));
            Assert.Equal(2, queue.Items[0].RepeatCount);

            clock.AdvanceSeconds(2);
            var replaced = queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "A3", DedupeKey: "a", DedupeMode: DedupeMode.Replace));

            Assert.Equal(2, queue.Items.Count);
            Assert.Equal("A3", queue.Items[0].Message, "Replace 必须保持原位置。");
            Assert.Equal(1, replaced.RepeatCount, "Replace 应把重复计数归为 1。");
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(3), replaced.ExpiresAt);
            Assert.Equal("B", queue.Items[1].Message);
        }

        private static void DedupeKeyIsNotDerivedFromTitle()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "内容1", "相同标题"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "内容2", "相同标题"));

            Assert.Equal(2, queue.Items.Count, "没有 DedupeKey 时，即使标题相同也不得合并。");

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "内容3", "标题甲", DedupeKey: "same"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "内容4", "标题乙", DedupeKey: "same"));

            Assert.Equal(3, queue.Items.Count, "同一 DedupeKey 必须合并，与标题无关。");
            Assert.Equal("内容4", queue.Items[2].Message);
            Assert.Equal(2, queue.Items[2].RepeatCount);
        }

        private static void MergeUsesNewDuration()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Warning, "W", DedupeKey: "w"));
            clock.AdvanceSeconds(1);
            var merged = queue.Enqueue(new NoticeRequest(
                NoticeLevel.Warning,
                "W2",
                DedupeKey: "w",
                Duration: TimeSpan.FromSeconds(10)));

            Assert.Equal(TimeSpan.FromSeconds(10), merged.Duration);
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(10), merged.ExpiresAt);
        }

        // ---------------------------------------------------- dedupe（级别升级）

        private static void MergeUpgradesWarningToError()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            var original = queue.Enqueue(new NoticeRequest(NoticeLevel.Warning, "W", DedupeKey: "k"));
            var id = original.Id;
            var sequence = original.Sequence;

            clock.AdvanceSeconds(1);
            var upgraded = queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E", DedupeKey: "k"));

            Assert.Equal(1, queue.Items.Count);
            Assert.Equal(id, upgraded.Id, "升级不得改变条目 Id。");
            Assert.Equal(sequence, upgraded.Sequence, "升级不得改变序号/位置。");
            Assert.Equal(NoticeLevel.Error, upgraded.Level);
            Assert.Equal(TimeSpan.FromSeconds(8), upgraded.Duration);
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(8), upgraded.ExpiresAt);
        }

        private static void MergeDoesNotDowngradeError()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E", DedupeKey: "k"));
            clock.AdvanceSeconds(1);
            var merged = queue.Enqueue(new NoticeRequest(NoticeLevel.Warning, "W", DedupeKey: "k"));

            Assert.Equal(NoticeLevel.Error, merged.Level, "错误级别不得被警告降级。");
            Assert.Equal(TimeSpan.FromSeconds(8), merged.Duration, "未升级时时长应保持错误级别 8 秒。");
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(8), merged.ExpiresAt);
        }

        private static void MergeUpgradeUsesErrorDefaultDuration()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            // 旧条目的显式 2 秒不应残留到升级后的错误条目。
            queue.Enqueue(new NoticeRequest(
                NoticeLevel.Warning, "W", DedupeKey: "k", Duration: TimeSpan.FromSeconds(2)));

            clock.AdvanceSeconds(1);
            var upgraded = queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E", DedupeKey: "k"));

            Assert.Equal(NoticeLevel.Error, upgraded.Level);
            Assert.Equal(TimeSpan.FromSeconds(8), upgraded.Duration);
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(8), upgraded.ExpiresAt);
        }

        private static void MergeDowngradeHonorsExplicitDuration()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E", DedupeKey: "k"));
            clock.AdvanceSeconds(1);
            var merged = queue.Enqueue(new NoticeRequest(
                NoticeLevel.Warning, "W", DedupeKey: "k", Duration: TimeSpan.FromSeconds(2)));

            Assert.Equal(NoticeLevel.Error, merged.Level, "级别仍为错误，不得降级。");
            Assert.Equal(TimeSpan.FromSeconds(2), merged.Duration, "显式 Duration 优先于级别默认值。");
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(2), merged.ExpiresAt);
        }

        private static void DefaultDurations()
        {
            Assert.Equal(TimeSpan.FromSeconds(3), NotificationQueue.DefaultDuration(NoticeLevel.Info));
            Assert.Equal(TimeSpan.FromSeconds(3), NotificationQueue.DefaultDuration(NoticeLevel.Success));
            Assert.Equal(TimeSpan.FromSeconds(5), NotificationQueue.DefaultDuration(NoticeLevel.Warning));
            Assert.Equal(TimeSpan.FromSeconds(8), NotificationQueue.DefaultDuration(NoticeLevel.Error));
        }

        private static void ExpiryOrder()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "3s"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Warning, "5s"));
            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "8s"));

            clock.AdvanceSeconds(3);
            Assert.True(queue.Expire());
            Assert.SequenceEqual(new[] { "5s", "8s" }, queue.Items.Select(i => i.Message));

            clock.AdvanceSeconds(2);
            Assert.True(queue.Expire());
            Assert.SequenceEqual(new[] { "8s" }, queue.Items.Select(i => i.Message));

            clock.AdvanceSeconds(3);
            Assert.True(queue.Expire());
            Assert.True(queue.IsEmpty);
        }

        private static void DismissCancelsExpiry()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            var item = queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "S"));
            Assert.True(queue.Dismiss(item.Id));
            Assert.False(queue.Dismiss(item.Id), "重复关闭应返回 false。");

            clock.AdvanceSeconds(10);
            Assert.False(queue.Expire());
            Assert.True(queue.IsEmpty);
        }

        private static void CustomDuration()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "1s", Duration: TimeSpan.FromSeconds(1)));
            clock.AdvanceSeconds(1);
            Assert.True(queue.Expire());
            Assert.True(queue.IsEmpty);
        }

        private static void PauseShouldFreezeExpiry()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "S"));
            clock.AdvanceSeconds(1);
            queue.SetPaused(true);
            clock.AdvanceSeconds(4); // 已超过原定 3 秒到期点

            Assert.False(queue.Expire(), "悬停暂停期间条目不应被到期清理。");
            Assert.Equal(1, queue.Items.Count);
        }

        private static void ResumeExtendsExpiry()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "S"));
            clock.AdvanceSeconds(1);
            queue.SetPaused(true);
            clock.AdvanceSeconds(1);
            queue.SetPaused(false); // 顺延 1 秒 -> 到期点 t0+4s

            clock.AdvanceSeconds(1);
            Assert.False(queue.Expire(), "顺延后 t0+3s 不应到期。");
            Assert.Equal(1, queue.Items.Count);

            clock.AdvanceSeconds(1);
            Assert.True(queue.Expire(), "t0+4s 应到期。");
            Assert.True(queue.IsEmpty);
        }

        private static void PauseAcrossMultipleExpiries()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Success, "S")); // t0+3s
            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E"));   // t0+8s

            clock.AdvanceSeconds(1);
            queue.SetPaused(true);
            clock.AdvanceSeconds(19); // t0+20s，跨过两个到期点

            Assert.False(queue.Expire());
            Assert.Equal(2, queue.Items.Count, "暂停期间即使跨过到期点也不得清理。");

            queue.SetPaused(false); // 顺延 19 秒：成功 t0+22s、错误 t0+27s

            clock.AdvanceSeconds(2);
            Assert.True(queue.Expire());
            Assert.SequenceEqual(new[] { "E" }, queue.Items.Select(i => i.Message));

            clock.AdvanceSeconds(5);
            Assert.True(queue.Expire());
            Assert.True(queue.IsEmpty);
        }

        private static void PauseExtendsErrorsToo()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);

            queue.Enqueue(new NoticeRequest(NoticeLevel.Error, "E"));
            clock.AdvanceSeconds(1);
            queue.SetPaused(true);
            clock.AdvanceSeconds(2);
            queue.SetPaused(false);
            var item = queue.Items.Single();

            // 原到期点 t0+8s，暂停 2 秒后顺延到 t0+10s；当前时刻 t0+3s。
            Assert.Equal(clock.Now + TimeSpan.FromSeconds(7), item.ExpiresAt);
        }
    }
}
