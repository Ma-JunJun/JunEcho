using System.Drawing;
using System.Runtime.Versioning;

using Win32Library.Common.Core;
using Win32Library.Window;
using Win32Library.WindowTools;

namespace Test
{
    [SupportedOSPlatform("windows10.0.14393")]
    internal class Program
    {
         static readonly InputWindowWatcher inputWindowWatcher = new();
        static long a = 0;
        static long b = 0;
         static WindowRectWatcher ? windowRectWatcher;
         static void Main(string[] args)
        {

            Console.WriteLine($"{WindowHelper.GetWindowRECT(WindowHelper.GetDesktopWindowHandle())}");


            foreach (var item in WindowHelper.EnumVisibleWindows())
            {
                Console.WriteLine($"窗口句柄：{item.hwnd}  窗口标题:{item.title}");
            }



            WindowHelper.NoActivateWindow(WindowHelper.GetCurrentProcessWindowHandle());
            if (!OperatingSystem.IsWindows())
            {
                Console.WriteLine("报意思，当前平台不支持哦~");
            }




            inputWindowWatcher.Blacklist.Add("系统");
            inputWindowWatcher.Blacklist.Add("Explorer.EXE");
            inputWindowWatcher.OnTextInputEnter += InputWindowWatcher_OnTextInputEnter;
            inputWindowWatcher.OnWindowLeave+= InputWindowWatcher_OnWindowLeave;
            inputWindowWatcher.Start();




            
            while (true) ;
            
        }

        private static  void InputWindowWatcher_OnTextInputEnter(nint hwnd, nint phwnd, WindowPoint point, WindowRECT rect)
        {
            Console.WriteLine($"index:{a} 检测到输入------>  控件句柄: 0x{hwnd:X}  顶层窗口: 0x{phwnd:X} 窗口：{WindowHelper.GetParentWindowTitle(phwnd)}");
            Console.WriteLine($"index:{a} 检测到输入------>  控件位置: {point.X}  {point.Y} PID:{WindowHelper.GetProcessPid(phwnd)} width:{rect.Width} height:{rect.Height}");
            a++;
            if(windowRectWatcher!= null)
            {
                windowRectWatcher.Stop();
            }
            windowRectWatcher = new(phwnd);
            windowRectWatcher.Start();
            windowRectWatcher.OnWindowResized += WindowRectWatcher_OnWindowResized;
        }

        private static void   WindowRectWatcher_OnWindowResized(nint arg1, WindowRECT arg2)
        {
            Console.WriteLine($"窗口的位置信息：{arg2.ToString()}");
        }

        private static  void InputWindowWatcher_OnWindowLeave(nint arg1, nint arg2)
        {
            if(windowRectWatcher != null)
                windowRectWatcher.Stop();
            Console.WriteLine($"{b++}-------------------------切换了窗口--------------------------");
        }
        ~Program()
        {
            inputWindowWatcher.Stop();

        }

    }
}
