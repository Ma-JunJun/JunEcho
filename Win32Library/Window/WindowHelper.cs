using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;

using Win32Library.Common.Core;
using Win32Library.WindowTools;

using Windows.Win32;                       // PInvoke 类所在的命名空间
using Windows.Win32.Foundation;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;


namespace Win32Library.Window
{
    [SupportedOSPlatform("windows10.0.14393")]
    public static class WindowHelper
    {
        static WindowHelper()
        {
            if (!OperatingSystem.IsWindows())
            {
                Debug.WriteLine("GetWindowInfo: Windows-only API (windows5.0+) - 当前平台不受支持。");
                return;
            }
        }
        public static WindowRECT GetWindowRECT(IntPtr hwnd)
        {
            PInvoke.GetWindowRect((HWND)hwnd, out RECT winRect);
            return WindowTools.Convert.ConvertToWindowRect(winRect);
        }

        public static WindowRECT GetActualWindowRect(IntPtr hwnd)
        {
            // 1. 获取原始（可能被虚拟化）的尺寸
            PInvoke.GetWindowRect((HWND)hwnd, out RECT winRect);
            // 2. 获取目标窗口的实际 DPI
            uint dpi = PInvoke.GetDpiForWindow(PInvoke.GetDesktopWindow());
            // 3. 计算缩放比例（96 为标准 DPI）
            float scale = dpi / 96.0f;
            // 4. 按比例计算真实的屏幕坐标和尺寸
            winRect.left = (int)Math.Round(winRect.left * scale);
            winRect.top = (int)Math.Round(winRect.top * scale);
            winRect.right = (int)Math.Round(winRect.right * scale);
            winRect.bottom = (int)Math.Round(winRect.bottom * scale);
            return WindowTools.Convert.ConvertToWindowRect(winRect);
        }

        public static int GetCalculateWindowDPI(int value)
        {

            uint dpi = PInvoke.GetDpiForWindow(PInvoke.GetDesktopWindow());
            float scale = dpi / 96.0f;
            return (int)Math.Round(value * scale);
        }

        public static string GetProcessDpiAwareness(IntPtr hwnd)
        {
            PInvoke.GetWindowThreadProcessId((HWND)hwnd, out uint pid);
            var process = Process.GetProcessById((int)pid);
            PInvoke.GetProcessDpiAwareness(process.SafeHandle, out PROCESS_DPI_AWARENESS awareness);
            return awareness.ToString();
        }

        public static IntPtr GetCurrentProcessWindowHandle()
        {
            return Process.GetCurrentProcess().MainWindowHandle;
        }

        /// <summary>获取桌面窗口句柄</summary>
        public static IntPtr GetDesktopWindowHandle()
        {
            return PInvoke.GetDesktopWindow();
        }

        /// <summary>移动窗口到指定位置（不改变大小和 Z 序）</summary>
        public static void MoveWindow(IntPtr hwnd, int x, int y)
        {
            PInvoke.SetWindowPos((HWND)hwnd, default, x, y, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER);
        }

        /// <summary>设置窗口大小（不改变位置和 Z 序）</summary>
        public static void ResizeWindow(IntPtr hwnd, int width, int height)
        {
            PInvoke.SetWindowPos((HWND)hwnd, default, 0, 0, width, height,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER);
        }

        /// <summary>恢复最小化的窗口</summary>
        public static void RestoreWindow(IntPtr hwnd)
        {
            PInvoke.ShowWindow((HWND)hwnd, SHOW_WINDOW_CMD.SW_RESTORE);
        }

        /// <summary>
        /// 将窗口设置为不可聚焦、工具窗口、置顶，使其不被 OnWindowLeave / OnTextInputEnter 识别，
        /// 也不会抢走焦点。
        /// </summary>
        public static void NoActivateWindow(IntPtr hwnd)
        {
            // 读取扩展样式
            int ex = (int)PInvoke.GetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);

            // 添加输入法候选窗的关键样式
            ex |= (int)WINDOW_EX_STYLE.WS_EX_NOACTIVATE;
            ex |= (int)WINDOW_EX_STYLE.WS_EX_TOOLWINDOW;
            ex |= (int)WINDOW_EX_STYLE.WS_EX_TOPMOST;

            // 写回样式
            PInvoke.SetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, ex);

            // 刷新窗口框架，同时推到置顶层（SWP_NOZORDER 会阻止置顶生效，必须去掉）
            PInvoke.SetWindowPos((HWND)hwnd, new HWND(-1), 0, 0, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
        }

        /// <summary>
        /// 取消 NoActivateWindow 的效果，恢复窗口为可聚焦、普通窗口。
        /// </summary>
        public static void ActivateWindow(IntPtr hwnd)
        {
            // 读取扩展样式
            int ex = (int)PInvoke.GetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);

            // 移除 NoActivate 添加的样式
            ex &= ~(int)WINDOW_EX_STYLE.WS_EX_NOACTIVATE;
            ex &= ~(int)WINDOW_EX_STYLE.WS_EX_TOOLWINDOW;
            ex &= ~(int)WINDOW_EX_STYLE.WS_EX_TOPMOST;

            // 写回样式
            PInvoke.SetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, ex);

            // 刷新窗口框架
            PInvoke.SetWindowPos((HWND)hwnd, default, 0, 0, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
        }

        /// <summary>获取窗口所属进程的 PID</summary>
        public static uint GetProcessPid(IntPtr hwnd)
        {
            PInvoke.GetWindowThreadProcessId((HWND)hwnd, out uint pid);
            return pid;
        }

        /// <summary>获取顶层父窗口的标题</summary>
        public static unsafe string GetParentWindowTitle(IntPtr hwnd)
        {
            HWND root = PInvoke.GetAncestor((HWND)hwnd, GET_ANCESTOR_FLAGS.GA_ROOT);
            if (root == default) return string.Empty;
            int len = PInvoke.GetWindowTextLength(root);
            if (len == 0) return string.Empty;
            char* p = stackalloc char[len + 1];
            PInvoke.GetWindowText(root, p, len + 1);
            return new string(p);
        }

        /// <summary>枚举所有可见窗口，返回标题与句柄列表</summary>
        public static unsafe List<(IntPtr hwnd, string title)> EnumVisibleWindows()
        {
            var list = new List<(IntPtr, string)>();
            PInvoke.EnumWindows((hWnd, _) => AddVisibleWindow(hWnd, list), default);
            return list;
        }

        private static unsafe BOOL AddVisibleWindow(HWND hWnd, List<(IntPtr, string)> list)
        {
            if (!PInvoke.IsWindowVisible(hWnd))
                return true;

            int len = PInvoke.GetWindowTextLength(hWnd);
            if (len == 0)
            {
                list.Add(((IntPtr)hWnd.Value, GetProcessFileName(hWnd)));
                return true;
            }

            char* p = stackalloc char[len + 1];
            PInvoke.GetWindowText(hWnd, p, len + 1);
            list.Add(((IntPtr)hWnd.Value, new string(p)));
            return true;
        }

        private static string GetProcessFileName(HWND hWnd)
        {
            try
            {
                PInvoke.GetWindowThreadProcessId(hWnd, out uint pid);
                if (pid == 0) return string.Empty;
                string? path = Process.GetProcessById((int)pid)?.MainModule?.FileName;
                return path is not null ? Path.GetFileName(path) : string.Empty;
            }
            catch { return string.Empty; }
        }
    }
}