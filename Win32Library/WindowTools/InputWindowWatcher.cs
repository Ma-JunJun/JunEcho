using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Win32Library.Common.Core;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Win32Library.WindowTools
{
    /// <summary>
    /// 监听焦点与前景窗口变化，通过检测插入符（Caret）判断是否为文本输入窗口。
    /// 前景变了 → OnWindowLeave；焦点变了 → 延时 80ms 等光标就位 → OnTextInputEnter。
    /// </summary>
    [SupportedOSPlatform("windows10.0.14393")]
    public sealed class InputWindowWatcher : IDisposable
    {
        // ====================================================================
        // 公开
        // ====================================================================

        public HashSet<string> Whitelist { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Blacklist { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Size MinWindowSize { get; set; } = new(500, 500);

        /// <summary>
        /// 切换到文本输入窗口时触发。
        /// (caretHwnd, rootHwnd, mousePos, windowRect)
        /// </summary>
        public event Action<IntPtr, IntPtr, WindowPoint, WindowRECT>? OnTextInputEnter;

        /// <summary>
        /// 前景窗口切换时触发（独立监听，不受白/黑名单、尺寸等过滤影响）。
        /// (prevForegroundHwnd, prevForegroundHwnd)
        /// </summary>
        public event Action<IntPtr, IntPtr>? OnWindowLeave;

        // ====================================================================
        // 内部状态 — 离开事件
        // ====================================================================

        private IntPtr _prevForeground;
        private IntPtr _lastLeaveHwnd;
        private long   _lastLeaveTime;
        private IntPtr _inputParentHwnd;

        // ====================================================================
        // 内部状态 — WinEvent
        // ====================================================================

        private HWINEVENTHOOK _hookFocus;
        private HWINEVENTHOOK _hookForeground;

        private Thread? _pumpThread;
        private CancellationTokenSource? _cts;
        private volatile bool _disposed;
        private readonly object _startLock = new();

        // ====================================================================
        // 构造 & 生命周期
        // ====================================================================

        public InputWindowWatcher() { }

        public void Start()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            lock (_startLock)
            {
                if (_pumpThread != null) return;

                _cts = new CancellationTokenSource();
                _pumpThread = new Thread(MessagePumpProc)
                {
                    IsBackground = true,
                    Name = nameof(InputWindowWatcher)
                };
                _pumpThread.Start();
            }
        }

        public void Stop()
        {
            Thread? thread;
            CancellationTokenSource? cts;
            lock (_startLock)
            {
                cts = _cts;
                thread = _pumpThread;
            }

            if (cts != null)
            {
                cts.Cancel();
                if (thread != null && thread.IsAlive)
                {
                    PInvoke.PostThreadMessage((uint)thread.ManagedThreadId, PInvoke.WM_QUIT, 0, 0);
                    thread.Join(TimeSpan.FromSeconds(3));
                }
                cts.Dispose();
            }

            lock (_startLock)
            {
                _cts = null;
                _pumpThread = null;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }

        // ====================================================================
        // 消息泵线程
        // ====================================================================

        private unsafe void MessagePumpProc()
        {
            var proc = new WINEVENTPROC(WinEventProc);

            _hookFocus = PInvoke.SetWinEventHook(
                PInvoke.EVENT_OBJECT_FOCUS,
                PInvoke.EVENT_OBJECT_FOCUS,
                default(HMODULE), proc, 0, 0,
                PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);

            _hookForeground = PInvoke.SetWinEventHook(
                PInvoke.EVENT_SYSTEM_FOREGROUND,
                PInvoke.EVENT_SYSTEM_FOREGROUND,
                default(HMODULE), proc, 0, 0,
                PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);

            // 启动时记录当前前景窗口，确保第一次切换即能触发离开
            _prevForeground = (nint)PInvoke.GetForegroundWindow();

            MSG msg;
            int ret;
            var cts = _cts;
            if (cts == null) return;
            var token = cts.Token;
            while (!token.IsCancellationRequested)
            {
                ret = PInvoke.GetMessage(&msg, default, 0, 0);
                if (ret <= 0) break;
                PInvoke.TranslateMessage(&msg);
                PInvoke.DispatchMessage(&msg);
            }

            if (!_hookFocus.IsNull)
            {
                PInvoke.UnhookWinEvent(_hookFocus);
                _hookFocus = default;
            }

            if (!_hookForeground.IsNull)
            {
                PInvoke.UnhookWinEvent(_hookForeground);
                _hookForeground = default;
            }

            GC.KeepAlive(proc);
        }

        // ====================================================================
        // WinEvent 回调
        // ====================================================================

        private unsafe void WinEventProc(
            HWINEVENTHOOK hWinEventHook, uint eventType,
            HWND hwnd, int idObject, int idChild,
            uint dwEventThread, uint dwmsEventTime)
        {
            // ---- 前景窗口变化 → 离开事件 ----
            if (eventType == PInvoke.EVENT_SYSTEM_FOREGROUND)
            {
                if (hwnd == default) { _prevForeground = default; return; }

                var leaveCb = OnWindowLeave;
                if (leaveCb != null && _prevForeground != default && _prevForeground != (nint)hwnd)
                {
                    // ????????????? OnTextInputEnter ????????
                    if (_inputParentHwnd != default)
                    {
                        IntPtr newParent = GetTopLevelWindow((nint)hwnd);
                        if (newParent == _inputParentHwnd) { _prevForeground = (nint)hwnd; return; }
                    }

                    // 50ms 内同一离开窗口不重复触发
                    long now = Environment.TickCount64;
                    if (_prevForeground != _lastLeaveHwnd || (now - _lastLeaveTime) > 50)
                    {
                        _lastLeaveHwnd = _prevForeground;
                        _lastLeaveTime = now;
                        leaveCb(_prevForeground, _prevForeground);
                    }
                }
                _prevForeground = (nint)hwnd;
                return;
            }

            // ---- 焦点变化 → 输入框检测 ----
            if (idObject != 0 && idObject != -4) return;
            if (hwnd == default || !PInvoke.IsWindow(hwnd)) return;

            var enterCb = OnTextInputEnter;
            if (enterCb == null) return;

            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                Thread.Sleep(80);

                GUITHREADINFO gti = new() { cbSize = (uint)Marshal.SizeOf<GUITHREADINFO>() };
                if (!PInvoke.GetGUIThreadInfo(dwEventThread, ref gti)) return;

                IntPtr caretHwnd = (nint)(gti.hwndCaret != default ? gti.hwndCaret : gti.hwndFocus);
                if (caretHwnd == default || !PInvoke.IsWindow(new HWND(caretHwnd))) return;

                IntPtr root = GetTopLevelWindow(caretHwnd);

                // 白名单 / 黑名单过滤（标题与进程名均参与匹配）
                if (Whitelist.Count > 0 || Blacklist.Count > 0)
                {
                    string? title = GetWindowTitle(root);
                    string? exeName = GetProcessFileName(root);

                    bool allowed = Whitelist.Count == 0
                                || (title != null && MatchesAny(title, Whitelist))
                                || (exeName != null && MatchesAny(exeName, Whitelist));
                    if (!allowed) return;

                    if (Blacklist.Count > 0)
                    {
                        bool blocked = (title != null && MatchesAny(title, Blacklist))
                                    || (exeName != null && MatchesAny(exeName, Blacklist));
                        if (blocked) return;
                    }
                }

                // 尺寸过滤器
                PInvoke.GetWindowRect(new HWND(root), out RECT rawRect);
                var windowRect = new WindowRECT(rawRect.left, rawRect.top, rawRect.right, rawRect.bottom);
                if (windowRect.Width < MinWindowSize.Width || windowRect.Height < MinWindowSize.Height)
                    return;

                PInvoke.GetCursorPos(out Point pt);
                var mousePos = new WindowPoint(pt.X, pt.Y);

                enterCb.Invoke(caretHwnd, root, mousePos, windowRect);
                _inputParentHwnd = root;
            }, null);
        }

        // ====================================================================
        // 辅助
        // ====================================================================

        private static IntPtr GetTopLevelWindow(IntPtr hwnd)
        {
            return (nint)PInvoke.GetAncestor(new HWND(hwnd), GET_ANCESTOR_FLAGS.GA_ROOTOWNER);
        }

        private static unsafe string? GetWindowTitle(IntPtr hwnd)
        {
            HWND h = new(hwnd);
            int len = PInvoke.GetWindowTextLength(h);
            if (len == 0) return null;
            char* p = stackalloc char[len + 1];
            PInvoke.GetWindowText(h, p, len + 1);
            return new string(p);
        }

        private static bool MatchesAny(string title, HashSet<string> patterns)
        {
            foreach (string p in patterns)
                if (title.Contains(p, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static string? GetProcessFileName(IntPtr hwnd)
        {
            try
            {
                PInvoke.GetWindowThreadProcessId(new HWND(hwnd), out uint pid);
                if (pid == 0) return null;
                string? path = Process.GetProcessById((int)pid)?.MainModule?.FileName;
                return path is not null ? Path.GetFileName(path) : null;
            }
            catch { return null; }
        }
    }
}