using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;

using Win32Library.Common.Core;
using Win32Library.WindowTools;

using Windows.Win32;                       // PInvoke 类所在的命名空间
using Windows.Win32.Foundation;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;
using Windows.Win32.UI.Input.KeyboardAndMouse;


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

            // 取消置顶：HWND_NOTOPMOST(-2) + 允许改 Z 序
            PInvoke.SetWindowPos((HWND)hwnd, new HWND(-2), 0, 0, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
        }

        /// <summary>
        /// 使用 SendInput 向目标窗口发送文本，直接利用 UTF-16 内码模拟按键，
        /// 任意 Unicode 字符（含中文）均可正确送达，无 ANSI/GBK 转码损耗。
        /// 发送前通过 BlockInput 阻塞用户物理输入（需管理员权限），
        /// 发送完成后立即解除，防止用户在发送过程中进行额外操作干扰目标窗口。
        /// </summary>
        /// <param name="hwnd">
        /// 目标窗口句柄。传 IntPtr.Zero 时直接发送到当前前台窗口，
        /// 否则会尝试将目标窗口拉到前台后再发送。
        /// </param>
        /// <param name="text">要发送的文本（支持中文等多字节字符）</param>
        /// <param name="appendEnter">为 true 时在文本末尾自动追加一次回车键（Enter），默认 false</param>
        public static unsafe void SendText(IntPtr hwnd, string text, bool appendEnter = false)
        {
            if (string.IsNullOrEmpty(text))
                return;

            bool blocked = false;
            try
            {
                // 阻塞用户物理输入（需管理员权限；失败时静默继续，不抛异常）
                blocked = PInvoke.BlockInput(true);

                // 指定了目标窗口时将其拉到前台
                if (hwnd != IntPtr.Zero)
                {
                    PInvoke.SetForegroundWindow((HWND)hwnd);
                }

                // 计算所需 INPUT 数量：每个字符一次按下+一次释放；appendEnter 时额外追加回车键的按下+释放
                int inputCount = text.Length * 2 + (appendEnter ? 2 : 0);
                INPUT[] inputs = new INPUT[inputCount];

                for (int i = 0; i < text.Length; i++)
                {
                    ushort ch = text[i];

                    // 按下 (key down)
                    inputs[i * 2] = new INPUT
                    {
                        type = INPUT_TYPE.INPUT_KEYBOARD,
                        Anonymous = new INPUT._Anonymous_e__Union
                        {
                            ki = new KEYBDINPUT
                            {
                                wVk = default,
                                wScan = ch,
                                dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE,
                                time = 0,
                                dwExtraInfo = UIntPtr.Zero
                            }
                        }
                    };

                    // 释放 (key up)
                    inputs[i * 2 + 1] = new INPUT
                    {
                        type = INPUT_TYPE.INPUT_KEYBOARD,
                        Anonymous = new INPUT._Anonymous_e__Union
                        {
                            ki = new KEYBDINPUT
                            {
                                wVk = default,
                                wScan = ch,
                                dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE | KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP,
                                time = 0,
                                dwExtraInfo = UIntPtr.Zero
                            }
                        }
                    };
                }

                if (appendEnter)
                {
                    int idx = text.Length * 2;
                    // 回车键按下
                    inputs[idx] = new INPUT
                    {
                        type = INPUT_TYPE.INPUT_KEYBOARD,
                        Anonymous = new INPUT._Anonymous_e__Union
                        {
                            ki = new KEYBDINPUT
                            {
                                wVk = (VIRTUAL_KEY)0x0D, // VK_RETURN
                                wScan = 0,
                                dwFlags = 0,
                                time = 0,
                                dwExtraInfo = UIntPtr.Zero
                            }
                        }
                    };
                    // 回车键释放
                    inputs[idx + 1] = new INPUT
                    {
                        type = INPUT_TYPE.INPUT_KEYBOARD,
                        Anonymous = new INPUT._Anonymous_e__Union
                        {
                            ki = new KEYBDINPUT
                            {
                                wVk = (VIRTUAL_KEY)0x0D, // VK_RETURN
                                wScan = 0,
                                dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP,
                                time = 0,
                                dwExtraInfo = UIntPtr.Zero
                            }
                        }
                    };
                }

                fixed (INPUT* pInputs = inputs)
                {
                    PInvoke.SendInput((uint)inputCount, pInputs, sizeof(INPUT));
                }
            }
            finally
            {
                if (blocked)
                    PInvoke.BlockInput(false);
            }
        }

        /// <summary>
        /// 向目标窗口发送快捷键组合，支持 Ctrl/Shift/Alt 修饰键与任意虚拟键码组合。
        /// 发送前通过 BlockInput 阻塞用户物理输入（需管理员权限），发送完成后立即解除。
        /// </summary>
        /// <param name="hwnd">
        /// 目标窗口句柄。传 IntPtr.Zero 时发送到当前前台窗口，
        /// 否则会尝试将目标窗口拉到前台后再发送。
        /// </param>
        /// <param name="vk">主键的虚拟键码（如 0x43 表示 'C'，参见 VK_ 常量）</param>
        /// <param name="modifiers">修饰键组合（可多选，如 ModifierKey.Ctrl | ModifierKey.Shift）</param>
        public static unsafe void SendKey(IntPtr hwnd, ushort vk, ModifierKey modifiers = ModifierKey.None)
        {
            bool blocked = false;
            try
            {
                blocked = PInvoke.BlockInput(true);

                if (hwnd != IntPtr.Zero)
                    PInvoke.SetForegroundWindow((HWND)hwnd);

                var inputs = new List<INPUT>(6);

                // 按下修饰键
                if ((modifiers & ModifierKey.Ctrl) != 0)
                    inputs.Add(CreateKeyInput(0x11, false)); // VK_CONTROL
                if ((modifiers & ModifierKey.Shift) != 0)
                    inputs.Add(CreateKeyInput(0x10, false)); // VK_SHIFT
                if ((modifiers & ModifierKey.Alt) != 0)
                    inputs.Add(CreateKeyInput(0x12, false)); // VK_MENU

                // 按下主键
                inputs.Add(CreateKeyInput(vk, false));
                // 释放主键
                inputs.Add(CreateKeyInput(vk, true));

                // 释放修饰键（逆序）
                if ((modifiers & ModifierKey.Alt) != 0)
                    inputs.Add(CreateKeyInput(0x12, true));
                if ((modifiers & ModifierKey.Shift) != 0)
                    inputs.Add(CreateKeyInput(0x10, true));
                if ((modifiers & ModifierKey.Ctrl) != 0)
                    inputs.Add(CreateKeyInput(0x11, true));

                var arr = inputs.ToArray();
                fixed (INPUT* pInputs = arr)
                {
                    PInvoke.SendInput((uint)arr.Length, pInputs, sizeof(INPUT));
                }
            }
            finally
            {
                if (blocked)
                    PInvoke.BlockInput(false);
            }
        }

        private static INPUT CreateKeyInput(ushort vk, bool keyUp)
        {
            return new INPUT
            {
                type = INPUT_TYPE.INPUT_KEYBOARD,
                Anonymous = new INPUT._Anonymous_e__Union
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = (VIRTUAL_KEY)vk,
                        wScan = 0,
                        dwFlags = keyUp ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0,
                        time = 0,
                        dwExtraInfo = UIntPtr.Zero
                    }
                }
            };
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
