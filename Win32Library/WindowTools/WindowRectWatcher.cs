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
    /// 监听指定窗口的位置移动、大小变化、最大化/取消最大化、最小化/恢复显示及关闭。
    /// </summary>
    [SupportedOSPlatform("windows10.0.14393")]
    public sealed class WindowRectWatcher : IDisposable
    {
        // ====================================================================
        // 静态回调委托（避免每次分配）
        // ====================================================================

        private static readonly WaitCallback s_fireMovedCb       = static s => { var (h, r, n) = ((Action<nint, WindowRECT>?, WindowRECT, nint))s!; h?.Invoke(n, r); };
        private static readonly WaitCallback s_fireResizedCb     = static s => { var (h, r, n) = ((Action<nint, WindowRECT>?, WindowRECT, nint))s!; h?.Invoke(n, r); };

        // 带排队去重的回调：执行时取 _pendingRect 最新值，然后清除 pending 标记
        private static readonly WaitCallback s_fireMovedDequeueCb   = static s =>
        {
            var (h, w) = ((Action<nint, WindowRECT>?, WindowRectWatcher))s!;
            RECT r = w._pendingRect;
            Volatile.Write(ref w._pendingMoved, 0);
            h?.Invoke(w._targetHwndNint, Convert.ConvertToWindowRect(r));
        };
        private static readonly WaitCallback s_fireResizedDequeueCb = static s =>
        {
            var (h, w) = ((Action<nint, WindowRECT>?, WindowRectWatcher))s!;
            RECT r = w._pendingRect;
            Volatile.Write(ref w._pendingResized, 0);
            h?.Invoke(w._targetHwndNint, Convert.ConvertToWindowRect(r));
        };
        private static readonly WaitCallback s_fireMaximizedCb   = static s => { var (h, r, n) = ((Action<nint, WindowRECT>?, WindowRECT, nint))s!; h?.Invoke(n, r); };
        private static readonly WaitCallback s_fireNormalizedCb = static s => { var (h, r, n) = ((Action<nint, WindowRECT>?, WindowRECT, nint))s!; h?.Invoke(n, r); };
        private static readonly WaitCallback s_fireMinimizedCb = static s => { var (h, r, n) = ((Action<nint, WindowRECT>?, WindowRECT, nint))s!; h?.Invoke(n, r); };
        private static readonly WaitCallback s_fireRestoredCb  = static s => { var (h, r, n) = ((Action<nint, WindowRECT>?, WindowRECT, nint))s!; h?.Invoke(n, r); };
        private static readonly WaitCallback s_fireClosedCb    = static s => { var (h, n) = ((Action<nint>?, nint))s!; h?.Invoke(n); };

        // ====================================================================
        // 事件
        // ====================================================================

        public event Action<IntPtr, WindowRECT>? OnWindowMoved;
        public event Action<IntPtr, WindowRECT>? OnWindowResized;
        public event Action<IntPtr, WindowRECT>? OnWindowMaximized;
        public event Action<IntPtr, WindowRECT>? OnWindowNormalized;
        public event Action<IntPtr, WindowRECT>? OnWindowMinimized;
        public event Action<IntPtr, WindowRECT>? OnWindowRestored;
        public event Action<IntPtr>? OnWindowClosed;

        /// <summary>被监听的窗口句柄。</summary>
        public IntPtr TargetHwnd => _targetHwndNint;

        // ====================================================================
        // 内部状态
        // ====================================================================

        private readonly HWND   _targetHwnd;
        private readonly nint   _targetHwndNint;
        private          RECT   _lastRect;
        private          bool   _wasMaximized;

        private HWINEVENTHOOK       _hook;
        private Thread?             _pumpThread;
        private CancellationTokenSource? _cts;
        private volatile bool       _disposed;
        private          int        _pendingMoved;     // 1 = 已有 Moved 在排队
        private          int        _pendingResized;   // 1 = 已有 Resized 在排队
        private          RECT       _pendingRect;      // 排队中的最新矩形

        // ====================================================================
        // 构造 & 生命周期
        // ====================================================================

        public WindowRectWatcher(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
                throw new ArgumentException("窗口句柄不能为空。", nameof(hwnd));

            _targetHwnd     = new HWND(hwnd);
            _targetHwndNint = hwnd;

            if (!PInvoke.IsWindow(_targetHwnd))
                throw new ArgumentException("指定的窗口句柄无效。", nameof(hwnd));
        }

        public void Start()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_pumpThread != null) return;

            PInvoke.GetWindowRect(_targetHwnd, out RECT initRect);
            _lastRect     = initRect;
            _wasMaximized = PInvoke.IsZoomed(_targetHwnd);

            _cts        = new CancellationTokenSource();
            _pumpThread = new Thread(MessagePumpProc)
            {
                IsBackground = true,
                Name = nameof(WindowRectWatcher)
            };
            _pumpThread.Start();
        }

        public void Stop()
        {
            var cts    = Interlocked.Exchange(ref _cts, null);
            var thread = _pumpThread;
            _pumpThread = null;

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
            uint processId;
            uint threadId = PInvoke.GetWindowThreadProcessId(_targetHwnd, &processId);

            _hook = PInvoke.SetWinEventHook(
                PInvoke.EVENT_SYSTEM_MINIMIZESTART,
                PInvoke.EVENT_OBJECT_LOCATIONCHANGE,
                default(HMODULE),
                proc,
                processId, threadId,
                PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);

            MSG msg;
            var token = _cts;
            if (token == null) return;
            while (!token.Token.IsCancellationRequested)
            {
                int ret = PInvoke.GetMessage(&msg, default, 0, 0);
                if (ret <= 0) break;
                PInvoke.TranslateMessage(&msg);
                PInvoke.DispatchMessage(&msg);
            }

            if (!_hook.IsNull)
            {
                PInvoke.UnhookWinEvent(_hook);
                _hook = default;
            }
            GC.KeepAlive(proc);
        }

        // ====================================================================
        // WinEvent 回调
        // ====================================================================

        private void WinEventProc(
            HWINEVENTHOOK hWinEventHook, uint eventType,
            HWND hwnd, int idObject, int idChild,
            uint dwEventThread, uint dwmsEventTime)
        {
            if (hwnd != _targetHwnd) return;

            if (eventType == PInvoke.EVENT_OBJECT_DESTROY)
            {
                if (idObject != 0) return;
                FireClosed();
            }
            else if (eventType == PInvoke.EVENT_SYSTEM_MINIMIZESTART ||
                     eventType == PInvoke.EVENT_OBJECT_HIDE)
            {
                if (idObject != 0) return;
                FireMinimized();
            }
            else if (eventType == PInvoke.EVENT_SYSTEM_MINIMIZEEND)
            {
                if (idObject != 0) return;
                FireRestored();
            }
            else if (eventType == PInvoke.EVENT_OBJECT_LOCATIONCHANGE)
            {
                HandleLocationChange();
            }
        }

        // ---- 位置变化 ----

        private void HandleLocationChange()
        {
            PInvoke.GetWindowRect(_targetHwnd, out RECT cur);

            // 最大化检测
            bool nowMaximized = PInvoke.IsZoomed(_targetHwnd);
            if (nowMaximized != Volatile.Read(ref _wasMaximized))
            {
                _wasMaximized = nowMaximized;
                if (nowMaximized)
                {
                    var h = OnWindowMaximized;
                    if (h != null)
                        ThreadPool.UnsafeQueueUserWorkItem(s_fireMaximizedCb,
                            (h, Convert.ConvertToWindowRect(cur), _targetHwndNint));
                }
                else
                {
                    var h = OnWindowNormalized;
                    if (h != null)
                        ThreadPool.UnsafeQueueUserWorkItem(s_fireNormalizedCb,
                            (h, Convert.ConvertToWindowRect(cur), _targetHwndNint));
                }
            }

            // 先比大小，大小一样就是移动，否则就是缩放
            RECT last = _lastRect;

            int curW = cur.right  - cur.left;
            int curH = cur.bottom - cur.top;
            int lstW = last.right  - last.left;
            int lstH = last.bottom - last.top;

            if (curW != lstW || curH != lstH)
            {
                // 尺寸变了 → 缩放（排队去重）
                _lastRect = cur;
                _pendingRect = cur;
                if (Interlocked.Exchange(ref _pendingResized, 1) == 0)
                {
                    var h = OnWindowResized;
                    if (h != null)
                        ThreadPool.UnsafeQueueUserWorkItem(s_fireResizedDequeueCb,
                            (h, this));
                }
            }
            else if (cur.left != last.left || cur.top != last.top)
            {
                // 尺寸没变、位置变了 → 移动（排队去重）
                _lastRect = cur;
                _pendingRect = cur;
                if (Interlocked.Exchange(ref _pendingMoved, 1) == 0)
                {
                    var h = OnWindowMoved;
                    if (h != null)
                        ThreadPool.UnsafeQueueUserWorkItem(s_fireMovedDequeueCb,
                            (h, this));
                }
            }
        }

        // ---- 最小化 ----

        private void FireMinimized()
        {
            _wasMaximized = false;

            var handler = OnWindowMinimized;
            if (handler == null) return;

            PInvoke.GetWindowRect(_targetHwnd, out RECT rect);
            ThreadPool.UnsafeQueueUserWorkItem(s_fireMinimizedCb,
                (handler, Convert.ConvertToWindowRect(rect), _targetHwndNint));
        }

        // ---- 恢复显示 ----

        private void FireRestored()
        {
            var handler = OnWindowRestored;
            if (handler == null) return;

            PInvoke.GetWindowRect(_targetHwnd, out RECT rect);
            ThreadPool.UnsafeQueueUserWorkItem(s_fireRestoredCb,
                (handler, Convert.ConvertToWindowRect(rect), _targetHwndNint));
        }

        // ---- 关闭 ----

        private void FireClosed()
        {
            var handler = OnWindowClosed;
            if (handler != null)
                ThreadPool.UnsafeQueueUserWorkItem(s_fireClosedCb, (handler, _targetHwndNint));
        }
    }
}