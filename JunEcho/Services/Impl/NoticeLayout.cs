using System;
using System.Collections.Generic;

namespace JunEcho.Services.Impl
{
    /// <summary>提示条的锚点方向。</summary>
    public enum NoticeAnchor
    {
        BottomCenter,
        TopCenter
    }

    /// <summary>DIP 坐标下的矩形（左上角 + 尺寸）。</summary>
    public readonly record struct NoticeRect(double X, double Y, double Width, double Height)
    {
        public double Right => X + Width;

        public double Bottom => Y + Height;

        public bool IntersectsWith(NoticeRect other)
        {
            return X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
        }

        public static NoticeRect FromBounds(double left, double top, double right, double bottom)
            => new(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    /// <summary>
    /// 通知堆叠的纯布局函数：只做数学，不接触任何窗口或控件。
    /// 输入锚点、工作区、各条高度、间距、边距、最大宽度与排除区，输出每条矩形（工作区坐标系）。
    /// 布局顺序恒为"锚点处的第一条在最靠近边缘的位置，后续条向远离锚点方向追加"，
    /// 因此新条目只会出现在远离锚点的一端，已有条目位置不受影响。
    /// </summary>
    public static class NoticeLayout
    {
        public static IReadOnlyList<NoticeRect> Compute(
            NoticeAnchor anchor,
            NoticeRect workArea,
            IReadOnlyList<double> heights,
            double spacing,
            double margin,
            double maxWidth,
            IReadOnlyList<NoticeRect>? exclusions = null)
        {
            if (heights is null || heights.Count == 0)
            {
                return Array.Empty<NoticeRect>();
            }

            var width = Math.Min(maxWidth, Math.Max(0, workArea.Width - margin * 2));
            if (width <= 0)
            {
                return Array.Empty<NoticeRect>();
            }

            var left = workArea.X + (workArea.Width - width) / 2;
            var results = new NoticeRect[heights.Count];

            if (anchor == NoticeAnchor.BottomCenter)
            {
                var cursor = workArea.Bottom - margin;
                for (var i = heights.Count - 1; i >= 0; i--)
                {
                    var height = Math.Max(0, heights[i]);
                    var top = cursor - height;

                    // 与排除区相交时整体上移到其上方（只取最靠上的那个）。
                    foreach (var exclusion in exclusions ?? Array.Empty<NoticeRect>())
                    {
                        var candidate = new NoticeRect(left, top, width, height);
                        if (candidate.IntersectsWith(exclusion))
                        {
                            top = Math.Min(top, exclusion.Y - spacing - height);
                        }
                    }

                    results[i] = new NoticeRect(left, top, width, height);
                    cursor = top - spacing;
                }

                return ClampToWorkArea(results, workArea);
            }

            var topCursor = workArea.Y + margin;
            for (var i = 0; i < heights.Count; i++)
            {
                var height = Math.Max(0, heights[i]);
                var top = topCursor;

                foreach (var exclusion in exclusions ?? Array.Empty<NoticeRect>())
                {
                    var candidate = new NoticeRect(left, top, width, height);
                    if (candidate.IntersectsWith(exclusion))
                    {
                        top = Math.Max(top, exclusion.Bottom + spacing);
                    }
                }

                results[i] = new NoticeRect(left, top, width, height);
                topCursor = top + height + spacing;
            }

            return ClampToWorkArea(results, workArea);
        }

        /// <summary>
        /// 越界时把整组矩形平移回工作区内（先避让、后夹取）。
        /// 总高超过工作区时以工作区上沿为界，保证不会画到屏幕外。
        /// </summary>
        private static IReadOnlyList<NoticeRect> ClampToWorkArea(NoticeRect[] rects, NoticeRect workArea)
        {
            if (rects.Length == 0)
            {
                return rects;
            }

            var union = Union(rects);
            var dy = 0d;

            if (union.Height >= workArea.Height || union.Y < workArea.Y)
            {
                dy = workArea.Y - union.Y;
            }
            else if (union.Bottom > workArea.Bottom)
            {
                dy = workArea.Bottom - union.Bottom;
            }

            if (dy == 0d)
            {
                return rects;
            }

            for (var i = 0; i < rects.Length; i++)
            {
                rects[i] = rects[i] with { Y = rects[i].Y + dy };
            }

            return rects;
        }

        /// <summary>多条矩形的最小外包（用于一次性摆放整个窗口）。</summary>
        public static NoticeRect Union(IReadOnlyList<NoticeRect> rects)
        {
            if (rects is null || rects.Count == 0)
            {
                return default;
            }

            var left = double.MaxValue;
            var top = double.MaxValue;
            var right = double.MinValue;
            var bottom = double.MinValue;

            foreach (var rect in rects)
            {
                left = Math.Min(left, rect.X);
                top = Math.Min(top, rect.Y);
                right = Math.Max(right, rect.Right);
                bottom = Math.Max(bottom, rect.Bottom);
            }

            return NoticeRect.FromBounds(left, top, right, bottom);
        }
    }
}
