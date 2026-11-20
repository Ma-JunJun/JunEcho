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

        /// <summary>目标窗口所属进程名（含扩展名，如 WeChat.exe）；取不到为空字符串。</summary>
        public string ProcessName { get; }

        /// <summary>目标窗口标题；取不到为空字符串。</summary>
        public string WindowTitle { get; }

        public AdsorptionTargetInfo(nint caretHwnd, nint rootHwnd, WindowPoint cursorPoint, WindowRECT targetRect,
            string? processName = null, string? windowTitle = null)
        {
            CaretHwnd = caretHwnd;
            RootHwnd = rootHwnd;
            CursorPoint = cursorPoint;
            TargetRect = targetRect;
            ProcessName = processName ?? string.Empty;
            WindowTitle = windowTitle ?? string.Empty;
        }
    }
}


