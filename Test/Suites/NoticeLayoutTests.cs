using System;
using System.Collections.Generic;
using System.Linq;

using JunEcho.Services.Impl;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>通知堆叠的纯布局：锚点、宽度夹取、排除区避让与溢出行为。</summary>
    internal static class NoticeLayoutTests
    {
        private static readonly NoticeRect WorkArea = new(0, 0, 800, 600);

        internal static void Register(TestRunner runner)
        {
            runner
                .Add("notify.layout", "上锚点：自上而下堆叠", TopAnchorStack)
                .Add("notify.layout", "下锚点：自下而上堆叠，索引 0 最靠上", BottomAnchorStack)
                .Add("notify.layout", "最大宽度受工作区与边距夹取", WidthClampedByMargin)
                .Add("notify.layout", "高度列表为空返回空结果", EmptyHeights)
                .Add("notify.layout", "下锚点遇排除区整体上移", BottomExclusionShiftsUp)
                .Add("notify.layout", "上锚点遇排除区整体下移", TopExclusionShiftsDown)
                .Add("notify.layout", "排除区为空集合与不传等价", EmptyExclusionsAreNoOp)
                .Add("notify.layout", "排除区仅边界相接不算相交", TouchingExclusionDoesNotShift)
                .Add("notify.layout", "总高超出工作区时夹取到上沿", OverflowIsClamped)
                .Add("notify.layout", "所有矩形均落在工作区内", AllRectsWithinWorkArea)
                .Add("notify.layout", "下锚点超高时最上一条贴工作区上沿", BottomOverflowTopItemPinned)
                .Add("notify.layout", "先避让排除区再统一夹取", ExclusionThenClamp)
                .Add("notify.layout", "零高度条目不产生额外位移", ZeroHeightItems)
                .Add("notify.layout", "Union 返回最小外包", UnionReturnsBoundingBox);
        }

        private static void TopAnchorStack()
        {
            var rects = NoticeLayout.Compute(
                NoticeAnchor.TopCenter,
                WorkArea,
                new double[] { 20, 30, 40 },
                spacing: 4,
                margin: 10,
                maxWidth: 400);

            Assert.Equal(3, rects.Count);
            Assert.Equal(new NoticeRect(200, 10, 400, 20), rects[0]);
            Assert.Equal(new NoticeRect(200, 34, 400, 30), rects[1]);
            Assert.Equal(new NoticeRect(200, 68, 400, 40), rects[2]);
        }

        private static void BottomAnchorStack()
        {
            var rects = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 20, 30, 40 },
                spacing: 4,
                margin: 10,
                maxWidth: 400);

            Assert.Equal(3, rects.Count);
            Assert.Equal(new NoticeRect(200, 492, 400, 20), rects[0]);
            Assert.Equal(new NoticeRect(200, 516, 400, 30), rects[1]);
            Assert.Equal(new NoticeRect(200, 550, 400, 40), rects[2]);
            Assert.Equal(590, rects[2].Bottom, "最后一条应贴住工作区底边减去边距。");
        }

        private static void WidthClampedByMargin()
        {
            var rects = NoticeLayout.Compute(
                NoticeAnchor.TopCenter,
                WorkArea,
                new double[] { 10 },
                spacing: 4,
                margin: 10,
                maxWidth: 1000);

            Assert.Equal(780, rects[0].Width);
            Assert.Equal(10, rects[0].X);
        }

        private static void EmptyHeights()
        {
            Assert.Equal(0, NoticeLayout.Compute(
                NoticeAnchor.TopCenter, WorkArea, Array.Empty<double>(), 4, 10, 400).Count);

            Assert.Equal(0, NoticeLayout.Compute(
                NoticeAnchor.TopCenter, WorkArea, new double[] { 10 }, 4, 10, 0).Count);
        }

        private static void BottomExclusionShiftsUp()
        {
            var exclusion = new NoticeRect(200, 540, 400, 60);
            var rects = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 20, 30, 40 },
                spacing: 4,
                margin: 10,
                maxWidth: 400,
                exclusions: new[] { exclusion });

            // 原本 (200,550,400,40) 与排除区相交，整体上移到排除区上方：540 - 4 - 40 = 496。
            Assert.Equal(496, rects[2].Y);
            Assert.Equal(462, rects[1].Y);
            Assert.Equal(438, rects[0].Y);
        }

        private static void TopExclusionShiftsDown()
        {
            var exclusion = new NoticeRect(200, 0, 400, 50);
            var rects = NoticeLayout.Compute(
                NoticeAnchor.TopCenter,
                WorkArea,
                new double[] { 20, 30 },
                spacing: 4,
                margin: 10,
                maxWidth: 400,
                exclusions: new[] { exclusion });

            Assert.Equal(54, rects[0].Y);
            Assert.Equal(78, rects[1].Y);
        }

        private static void EmptyExclusionsAreNoOp()
        {
            var heights = new double[] { 20, 30, 40 };
            var without = NoticeLayout.Compute(NoticeAnchor.BottomCenter, WorkArea, heights, 4, 10, 400);
            var withNull = NoticeLayout.Compute(NoticeAnchor.BottomCenter, WorkArea, heights, 4, 10, 400, exclusions: null);
            var withEmpty = NoticeLayout.Compute(NoticeAnchor.BottomCenter, WorkArea, heights, 4, 10, 400, exclusions: Array.Empty<NoticeRect>());

            Assert.SequenceEqual(without, withNull);
            Assert.SequenceEqual(without, withEmpty);
        }

        private static void TouchingExclusionDoesNotShift()
        {
            // 相交判定为严格小于：底边与排除区顶边刚好相接时不位移。
            var exclusion = new NoticeRect(200, 590, 400, 10);
            var rects = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 40 },
                spacing: 4,
                margin: 10,
                maxWidth: 400,
                exclusions: new[] { exclusion });

            Assert.Equal(550, rects[0].Y);
        }

        private static void OverflowIsClamped()
        {
            // 下锚点：原始 rect0.Y=-214、rect1.Y=190，总高 804 ≥ 600，整组下移 214。
            var bottom = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 400, 400 },
                spacing: 4,
                margin: 10,
                maxWidth: 400);

            Assert.Equal(0, bottom[0].Y);
            Assert.Equal(404, bottom[1].Y);

            // 上锚点：原始 rect0.Y=10、rect1.Y=414，整组上移 10。
            var top = NoticeLayout.Compute(
                NoticeAnchor.TopCenter,
                WorkArea,
                new double[] { 400, 400 },
                spacing: 4,
                margin: 10,
                maxWidth: 400);

            Assert.Equal(0, top[0].Y);
            Assert.Equal(404, top[1].Y);
        }

        private static void AllRectsWithinWorkArea()
        {
            // 排除区把整组顶出上沿，但总高 404 < 600，夹取后应完整落回工作区。
            var rects = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 200, 200 },
                spacing: 4,
                margin: 10,
                maxWidth: 400,
                exclusions: new[] { new NoticeRect(0, 300, 800, 300) });

            foreach (var rect in rects)
            {
                Assert.True(rect.Y >= WorkArea.Y, $"条目 Y={rect.Y} 越出工作区上沿。");
                Assert.True(rect.Bottom <= WorkArea.Bottom, $"条目底边 {rect.Bottom} 越出工作区下沿。");
            }

            Assert.Equal(0, rects[0].Y);
            Assert.Equal(204, rects[1].Y);
        }

        private static void BottomOverflowTopItemPinned()
        {
            var rects = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 400, 400 },
                spacing: 4,
                margin: 10,
                maxWidth: 400);

            Assert.Equal(WorkArea.Y, rects[0].Y, "超高时最上一条应贴工作区上沿。");
        }

        private static void ExclusionThenClamp()
        {
            // 先避让：底边 590 起算，最后一条 (Y=290,H=300) 与排除区(450~600)相交，上移到 146；
            // 随后整组 Y=-158，再统一下移 158 贴住上沿。
            var exclusion = new NoticeRect(0, 450, 800, 150);
            var rects = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 300, 300 },
                spacing: 4,
                margin: 10,
                maxWidth: 400,
                exclusions: new[] { exclusion });

            Assert.Equal(0, rects[0].Y);
            Assert.Equal(304, rects[1].Y);
            Assert.Equal(604, rects[1].Bottom);
        }

        private static void ZeroHeightItems()
        {
            var rects = NoticeLayout.Compute(
                NoticeAnchor.BottomCenter,
                WorkArea,
                new double[] { 0, 20 },
                spacing: 4,
                margin: 10,
                maxWidth: 400);

            Assert.Equal(570, rects[1].Y);
            Assert.Equal(566, rects[0].Y);
            Assert.Equal(0, rects[0].Height);
        }

        private static void UnionReturnsBoundingBox()
        {
            var union = NoticeLayout.Union(new List<NoticeRect>
            {
                new(200, 400, 400, 40),
                new(200, 446, 400, 30),
            });

            Assert.Equal(new NoticeRect(200, 400, 400, 76), union);
            Assert.Equal(default, NoticeLayout.Union(Array.Empty<NoticeRect>()));
        }
    }
}
