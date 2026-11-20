using System;
using System.Collections.Generic;
using System.Linq;

using JunEcho.Services;
using JunEcho.Services.Impl;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>静默决策与静默账本：不占可见容量、错误不可静默、有界与快照隔离。</summary>
    internal static class NotificationSilentTests
    {
        internal static void Register(TestRunner runner)
        {
            runner
                .Add("notify.silent", "静默矩阵：只有非错误的显式静默才走静默", ShouldSilenceMatrix)
                .Add("notify.silent", "错误 + Silent 强制进入可见队列", ErrorSilentIsPresented)
                .Add("notify.silent", "静默事件不占可见队列容量", SilentDoesNotConsumeVisibleCapacity)
                .Add("notify.silent", "账本写满 200 后挤出最旧", LedgerEvictsOldestBeyondCapacity)
                .Add("notify.silent", "快照返回副本，外部修改与后续写入互不影响", SnapshotIsCopy);
        }

        private static void ShouldSilenceMatrix()
        {
            Assert.True(NoticePolicy.ShouldSilence(NoticeLevel.Info, silent: true));
            Assert.True(NoticePolicy.ShouldSilence(NoticeLevel.Success, silent: true));
            Assert.True(NoticePolicy.ShouldSilence(NoticeLevel.Warning, silent: true));
            Assert.False(NoticePolicy.ShouldSilence(NoticeLevel.Error, silent: true), "错误不允许静默。");

            Assert.False(NoticePolicy.ShouldSilence(NoticeLevel.Error, silent: false));
            Assert.False(NoticePolicy.ShouldSilence(NoticeLevel.Warning, silent: false));
        }

        private static void ErrorSilentIsPresented()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);
            var ledger = new SilentNoticeLedger();

            var request = new NoticeRequest(NoticeLevel.Error, "必须被看到", Silent: true);
            if (NoticePolicy.ShouldSilence(request.Level, request.Silent))
            {
                ledger.Add(request);
            }
            else
            {
                queue.Enqueue(request);
            }

            Assert.Equal(1, queue.Items.Count);
            Assert.Equal(NoticeLevel.Error, queue.Items[0].Level);
            Assert.Equal(0, ledger.Count);
        }

        private static void SilentDoesNotConsumeVisibleCapacity()
        {
            var clock = new FakeClock();
            var queue = new NotificationQueue(() => clock.Now);
            var ledger = new SilentNoticeLedger();

            for (var i = 1; i <= 3; i++)
            {
                queue.Enqueue(new NoticeRequest(NoticeLevel.Success, $"可见{i}"));
            }

            for (var i = 1; i <= 5; i++)
            {
                var silent = new NoticeRequest(NoticeLevel.Success, $"静默{i}", Silent: true);
                if (NoticePolicy.ShouldSilence(silent.Level, silent.Silent))
                {
                    ledger.Add(silent);
                }
            }

            Assert.Equal(3, queue.Items.Count);
            Assert.SequenceEqual(new[] { "可见1", "可见2", "可见3" }, queue.Items.Select(i => i.Message));
            Assert.Equal(5, ledger.Count);
            Assert.SequenceEqual(new[] { "静默1", "静默2", "静默3", "静默4", "静默5" },
                ledger.Snapshot().Select(r => r.Message));
        }

        private static void LedgerEvictsOldestBeyondCapacity()
        {
            var ledger = new SilentNoticeLedger();
            Assert.Equal(200, SilentNoticeLedger.Capacity);

            for (var i = 0; i <= SilentNoticeLedger.Capacity; i++)
            {
                ledger.Add(new NoticeRequest(NoticeLevel.Info, $"事件{i}", Silent: true));
            }

            Assert.Equal(SilentNoticeLedger.Capacity, ledger.Count);

            var snapshot = ledger.Snapshot();
            Assert.Equal("事件1", snapshot[0].Message, "第 201 条写入应挤掉最早的事件0。");
            Assert.Equal("事件200", snapshot[^1].Message);
            Assert.Equal(0, ledger.Snapshot().Count(r => r.Message == "事件0"), "最旧事件应已被挤出。");
        }

        private static void SnapshotIsCopy()
        {
            var ledger = new SilentNoticeLedger();
            ledger.Add(new NoticeRequest(NoticeLevel.Info, "A", Silent: true));
            ledger.Add(new NoticeRequest(NoticeLevel.Info, "B", Silent: true));

            var snapshot = ledger.Snapshot();
            Assert.Equal(2, snapshot.Count);

            // 后续写入不得改变已取快照。
            ledger.Add(new NoticeRequest(NoticeLevel.Info, "C", Silent: true));
            Assert.Equal(2, snapshot.Count);

            // 外部修改快照数组不得污染账本内部。
            if (snapshot is NoticeRequest[] array)
            {
                array[0] = new NoticeRequest(NoticeLevel.Error, "被篡改");
            }

            Assert.SequenceEqual(new[] { "A", "B", "C" }, ledger.Snapshot().Select(r => r.Message));
        }
    }
}
