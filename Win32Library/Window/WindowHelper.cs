using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Win32Library.Common.Core;
using Win32Library.WindowTools;

using Windows.Win32;                       // PInvoke 类所在的命名空间
using Windows.Win32.Foundation;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.Input.Ime;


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

        /// <summary>获取当前前台窗口句柄</summary>
        public static IntPtr GetForegroundWindowHandle()
        {
            return (nint)PInvoke.GetForegroundWindow();
        }

        /// <summary>获取指定窗口的 DPI 值（96 为 100%）；句柄为 0 时返回 0。</summary>
        public static uint GetDpiForWindow(IntPtr hwnd)
        {
            return PInvoke.GetDpiForWindow((HWND)hwnd);
        }

        /// <summary>把指定窗口置前；句柄为 0 或系统拒绝时返回 false。</summary>
        public static bool SetForegroundWindow(IntPtr hwnd)
        {
            return hwnd != IntPtr.Zero && PInvoke.SetForegroundWindow((HWND)hwnd);
        }

        /// <summary>读取 32 位窗口属性（如 GWL_STYLE / GWL_EXSTYLE）；指针类索引不适用。</summary>
        public static int GetWindowLongValue(IntPtr hwnd, int index)
        {
            return PInvoke.GetWindowLong((HWND)hwnd, (WINDOW_LONG_PTR_INDEX)index);
        }

        /// <summary>把窗口客户区坐标转换为屏幕坐标。</summary>
        public static bool ClientToScreen(IntPtr hwnd, ref int x, ref int y)
        {
            var point = new System.Drawing.Point(x, y);
            if (!PInvoke.ClientToScreen((HWND)hwnd, ref point))
            {
                return false;
            }

            x = point.X;
            y = point.Y;
            return true;
        }

        /// <summary>判断窗口是否属于当前进程（主窗口、浮窗等自有窗口）。</summary>
        public static bool IsOwnProcessWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }

            PInvoke.GetWindowThreadProcessId((HWND)hwnd, out uint pid);
            return pid != 0 && pid == (uint)Environment.ProcessId;
        }

        /// <summary>
        /// 标记为工具窗口：不占任务栏、不进 Alt+Tab，同时显式清掉 NOACTIVATE，
        /// 保证浮窗仍可被点击激活并接受键盘输入。
        /// </summary>
        public static void MarkToolWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int ex = (int)PInvoke.GetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            int updated = (ex | (int)WINDOW_EX_STYLE.WS_EX_TOOLWINDOW)
                          & ~(int)WINDOW_EX_STYLE.WS_EX_NOACTIVATE;

            if (updated == ex)
            {
                return;
            }

            PInvoke.SetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, updated);
            PInvoke.SetWindowPos((HWND)hwnd, default, 0, 0, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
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
        /// 去掉窗口的系统边框：清 WS_CAPTION/WS_THICKFRAME/WS_BORDER/WS_DLGFRAME/WS_SYSMENU
        /// 与 WS_EX_WINDOWEDGE/CLIENTEDGE/DLGMODALFRAME/STATICEDGE，再通知系统重算非客户区。
        /// 仅用于无边框浮层；WS_EX_WINDOWEDGE 会让 user32 画一圈凸起边缘（浅色下即白边）。
        /// </summary>
        public static void RemoveWindowBorder(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int style = (int)PInvoke.GetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
            int newStyle = style & ~(WsCaption | WsThickFrame | WsBorder | WsDlgFrame | WsSysMenu);
            if (newStyle != style)
            {
                PInvoke.SetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE, newStyle);
            }

            int ex = (int)PInvoke.GetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            int newEx = ex & ~(WsExWindowEdge | WsExClientEdge | WsExDlgModalFrame | WsExStaticEdge);
            if (newEx != ex)
            {
                PInvoke.SetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, newEx);
            }

            PInvoke.SetWindowPos((HWND)hwnd, default, 0, 0, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_NOMOVE |
                SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER |
                SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        }

        // 窗口样式位（CsWin32 在该工程未生成 WINDOW_STYLE 枚举，这里用显式常量）。
        private const int WsCaption = 0x00C00000;
        private const int WsThickFrame = 0x00040000;
        private const int WsBorder = 0x00800000;
        private const int WsDlgFrame = 0x00400000;
        private const int WsSysMenu = 0x00080000;
        private const int WsExWindowEdge = 0x00000100;
        private const int WsExClientEdge = 0x00000200;
        private const int WsExDlgModalFrame = 0x00000001;
        private const int WsExStaticEdge = 0x00020000;

        /// <summary>
        /// 仅增删 WS_EX_NOACTIVATE，不改动 TOOLWINDOW/TOPMOST、不刷新窗口框架，
        /// 用于吸附期间按需临时允许/禁止激活，避免位置、尺寸与 Z 序跳动。
        /// </summary>
        public static void SetNoActivate(IntPtr hwnd, bool noActivate)
        {
            int ex = (int)PInvoke.GetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            int updated = noActivate
                ? ex | (int)WINDOW_EX_STYLE.WS_EX_NOACTIVATE
                : ex & ~(int)WINDOW_EX_STYLE.WS_EX_NOACTIVATE;

            if (updated != ex)
            {
                PInvoke.SetWindowLong((HWND)hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, updated);
            }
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

        // 单个字符消息的同步发送超时：目标线程无响应时中止，不无限阻塞调用方。
        private const uint CharSendTimeoutMs = 100;

        // Enter／修饰键仍通过 SendInput 注入；失败时按事件偏移续发，不重发已插入事件。
        private const int MaxSendAttemptsPerChunk = 3;

        // WM_CHAR：文本直接以字符消息投递给输入控件，绕过目标的键盘/输入法管线。
        private const uint WmChar = 0x0102;

        // 激活目标窗口的有界等待：只在“尚未观察到前台切换”时轮询，不做与状态无关的盲等。
        private const int ForegroundSettleMs = 120;
        private const int ForegroundPollMs = 5;

        private const ushort VkReturn = 0x0D;

        // VK_SHIFT / VK_CONTROL / VK_MENU / VK_LWIN / VK_RWIN
        private static readonly ushort[] ModifierVirtualKeys = { 0x10, 0x11, 0x12, 0x5B, 0x5C };

        /// <summary>
        /// 向目标窗口发送文本。文本字符以 WM_CHAR 直接投递给目标输入控件，
        /// 不再逐个注入 WM_KEYDOWN/WM_KEYUP，因此目标输入法/TSF 不会把中文标点当成
        /// 键盘输入再处理一次（那会导致“标点重复、紧随其后的字符被顶替”）。
        /// 发送前通过 BlockInput 阻塞用户物理输入（需管理员权限），发送完成后立即解除。
        /// </summary>
        /// <param name="hwnd">
        /// 目标窗口或输入控件句柄。传 IntPtr.Zero 时使用当前前台窗口，
        /// 否则会先把目标窗口拉到前台；未能观察到前台切换时不发送，避免文本落入其它窗口。
        /// </param>
        /// <param name="text">要发送的文本（支持中文、代理对与较长文本）</param>
        /// <param name="appendEnter">为 true 时在文本末尾自动追加一次回车键（Enter），默认 false</param>
        public static unsafe void SendText(IntPtr hwnd, string text, bool appendEnter = false)
        {
            if (string.IsNullOrEmpty(text) && !appendEnter)
                return;

            string payload = string.IsNullOrEmpty(text) ? string.Empty : NormalizeLineBreaks(text);

            bool blocked = false;
            try
            {
                // 阻塞用户物理输入（需管理员权限；失败时静默继续，不抛异常）
                blocked = PInvoke.BlockInput(true);

                // 指定了目标窗口时先拉前台，并确认前台真的切换过去。
                if (hwnd != IntPtr.Zero && !TryActivateTarget(hwnd))
                {
                    return;
                }

                // 解析真正接收字符的控件：传入顶层窗口时取焦点控件。
                var target = ResolveTextTarget(hwnd);

                // 目标停在输入法组字状态时，先“完成”组字（保留已输入内容）而不是取消。
                if (target != IntPtr.Zero)
                {
                    CommitImeComposition(target);
                }

                // SendInput 不会重置键盘状态：按住修饰键时注入的字符会变成快捷键，
                // 官方文档要求在调用前检查并纠正键盘状态。
                ReleaseHeldModifiers();

                // 文本按 UTF-16 单元顺序以 WM_CHAR 同步投递到输入控件，顺序有保证。
                if (!SendChars(target, payload))
                {
                    return;
                }

                if (appendEnter)
                {
                    SendEnter();
                }
            }
            finally
            {
                if (blocked)
                    PInvoke.BlockInput(false);
            }
        }

        /// <summary>
        /// Win32 编辑控件只在 WM_CHAR 收到 CR(0x0D) 时换行，单纯的 LF(0x0A) 会被忽略；
        /// 发送前把 CRLF 与单独 LF 统一成 CR，避免换行符被吞掉。
        /// </summary>
        private static string NormalizeLineBreaks(string text)
        {
            if (text.IndexOf('\n') < 0)
            {
                return text;
            }

            return text.Replace("\r\n", "\r", StringComparison.Ordinal).Replace('\n', '\r');
        }

        /// <summary>
        /// 把目标窗口拉到前台，并只在确实观察到前台切换后才返回 true。
        /// 否则注入的按键会落进当前前台窗口（例如超级输入浮窗自身），表现为整段或开头文本丢失。
        /// </summary>
        private static bool TryActivateTarget(IntPtr hwnd)
        {
            var root = (nint)PInvoke.GetAncestor((HWND)hwnd, GET_ANCESTOR_FLAGS.GA_ROOT);
            if (root == 0)
            {
                root = hwnd;
            }

            if (GetForegroundWindowHandle() == root)
            {
                return true;
            }

            PInvoke.SetForegroundWindow((HWND)root);

            for (var waited = 0; waited <= ForegroundSettleMs; waited += ForegroundPollMs)
            {
                if (GetForegroundWindowHandle() == root)
                {
                    return true;
                }

                Thread.Sleep(ForegroundPollMs);
            }

            return GetForegroundWindowHandle() == root;
        }

        /// <summary>
        /// 目标窗口若存在未完成的输入法组字，先将其“完成”（CPS_COMPLETE），
        /// 让已组字内容按原样上屏，随后注入的 Unicode 字符才不会被组字上下文截走。
        /// 没有组字时该调用是无副作用的失败返回。
        /// </summary>
        private static unsafe void CommitImeComposition(IntPtr hwnd)
        {
            var himc = PInvoke.ImmGetContext((HWND)hwnd);
            if (himc.Value == null)
            {
                return;
            }

            try
            {
                PInvoke.ImmNotifyIME(himc, NOTIFY_IME_ACTION.NI_COMPOSITIONSTR, NOTIFY_IME_INDEX.CPS_COMPLETE, 0);
            }
            finally
            {
                PInvoke.ImmReleaseContext((HWND)hwnd, himc);
            }
        }

        /// <summary>
        /// 纠正调用瞬间仍处于按下状态的修饰键。按住 Ctrl/Shift/Alt/Win 时，
        /// 注入的字符会被目标窗口解释成快捷键或被组合掉，是“吞字/串字”的来源之一。
        /// </summary>
        private static unsafe void ReleaseHeldModifiers()
        {
            List<INPUT>? releases = null;
            foreach (var vk in ModifierVirtualKeys)
            {
                if ((PInvoke.GetAsyncKeyState(vk) & 0x8000) == 0)
                {
                    continue;
                }

                (releases ??= new List<INPUT>(ModifierVirtualKeys.Length)).Add(CreateKeyInput(vk, keyUp: true));
            }

            if (releases is null)
            {
                return;
            }

            var inputs = releases.ToArray();
            fixed (INPUT* pInputs = inputs)
            {
                PInvoke.SendInput((uint)inputs.Length, pInputs, sizeof(INPUT));
            }
        }

        /// <summary>
        /// 解析真正接收字符的输入控件：传入控件句柄时直接使用；
        /// 传入顶层窗口时取该窗口线程的焦点控件，取不到再退回顶层窗口。
        /// </summary>
        private static IntPtr ResolveTextTarget(IntPtr hwnd)
        {
            var window = hwnd != IntPtr.Zero ? hwnd : GetForegroundWindowHandle();
            if (window == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            var root = (nint)PInvoke.GetAncestor((HWND)window, GET_ANCESTOR_FLAGS.GA_ROOT);
            if (root == 0)
            {
                root = window;
            }

            // 传入的已是子控件（如吸附目标记录的 CaretHwnd），直接作为投递目标。
            if (window != root)
            {
                return window;
            }

            var threadId = PInvoke.GetWindowThreadProcessId((HWND)root, out _);
            if (threadId == 0)
            {
                return root;
            }

            var info = new GUITHREADINFO { cbSize = (uint)Marshal.SizeOf<GUITHREADINFO>() };
            if (PInvoke.GetGUIThreadInfo(threadId, ref info))
            {
                var focus = (nint)info.hwndFocus;
                if (focus != 0 && PInvoke.IsWindow((HWND)focus))
                {
                    return focus;
                }

                var caret = (nint)info.hwndCaret;
                if (caret != 0 && PInvoke.IsWindow((HWND)caret))
                {
                    return caret;
                }
            }

            return root;
        }

        /// <summary>
        /// 按 UTF-16 单元顺序，以 WM_CHAR 同步投递文本。
        /// 直接走字符消息而不是键盘事件，可绕开目标输入法/TSF 对中文标点的二次处理
        /// （那正是“标点被重复、紧随其后的字符被顶替”的来源）。
        /// 代理对的两个单元仍严格相邻；任一字符发送失败立即停止，不重发（避免重复字符）。
        /// </summary>
        private static unsafe bool SendChars(IntPtr target, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return true;
            }

            if (target == IntPtr.Zero)
            {
                return false;
            }

            foreach (var ch in text)
            {
                // lParam = 1：重复计数 1、扫描码 0，与键盘产生的 WM_CHAR 结构一致。
                var sent = PInvoke.SendMessageTimeout(
                    (HWND)target,
                    WmChar,
                    (WPARAM)(nuint)ch,
                    (LPARAM)1,
                    SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_ABORTIFHUNG | SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_BLOCK,
                    CharSendTimeoutMs,
                    out _);

                if (sent == 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 发送一组输入并校验结果：SendInput 返回成功插入的事件数，
        /// 未插入的尾部从事件偏移处续发（偏移可能落在某个字符的 key up 上，语义仍然正确）。
        /// </summary>
        private static unsafe bool SendInputs(INPUT[] inputs)
        {
            var offset = 0;
            for (var attempt = 0; attempt < MaxSendAttemptsPerChunk && offset < inputs.Length; attempt++)
            {
                fixed (INPUT* pInputs = &inputs[offset])
                {
                    var sent = PInvoke.SendInput((uint)(inputs.Length - offset), pInputs, sizeof(INPUT));
                    if (sent == 0)
                    {
                        // 输入队列暂不可用或被 UIPI 拦截（系统不会在返回值中区分原因）：
                        // 让出时间片后重试，仍失败则不再续发。
                        Thread.Yield();
                        continue;
                    }

                    offset += (int)sent;
                }
            }

            return offset == inputs.Length;
        }

        private static void SendEnter()
        {
            var inputs = new INPUT[2];
            inputs[0] = CreateKeyInput(VkReturn, keyUp: false);
            inputs[1] = CreateKeyInput(VkReturn, keyUp: true);
            SendInputs(inputs);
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

        /// <summary>取窗口所属进程的文件名（含扩展名，如 WeChat.exe）；取不到返回空字符串。</summary>
        public static string GetProcessName(IntPtr hwnd)
        {
            try
            {
                var pid = GetProcessPid(hwnd);
                if (pid == 0)
                {
                    return string.Empty;
                }

                using var process = Process.GetProcessById((int)pid);
                var path = process.MainModule?.FileName;
                if (!string.IsNullOrEmpty(path))
                {
                    return Path.GetFileName(path);
                }

                var name = process.ProcessName;
                return string.IsNullOrEmpty(name) ? string.Empty : name + ".exe";
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>取窗口标题；取不到返回空字符串。</summary>
        public static string GetWindowTitle(IntPtr hwnd)
        {
            try
            {
                return GetParentWindowTitle(hwnd);
            }
            catch
            {
                return string.Empty;
            }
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
