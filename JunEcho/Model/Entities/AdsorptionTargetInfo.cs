using System;

using Win32Library.Common.Core;
using Win32Library.Window;

namespace JunEcho.Model.Entities
{
    /// <summary>
    /// Snapshot of the target window when text input focus is detected.
    /// Exposed as a public read-only property so other pages can observe it.
    /// </summary>
    public sealed class AdsorptionTargetInfo
    {
        public nint CaretHwnd { get; }
        public nint RootHwnd { get; }
        public WindowPoint CursorPoint { get; }
        public WindowRECT TargetRect { get; }

        public AdsorptionTargetInfo(nint caretHwnd, nint rootHwnd, WindowPoint cursorPoint, WindowRECT targetRect)
        {
            CaretHwnd = caretHwnd;
            RootHwnd = rootHwnd;
            CursorPoint = cursorPoint;
            TargetRect = targetRect;
        }
    }
}


