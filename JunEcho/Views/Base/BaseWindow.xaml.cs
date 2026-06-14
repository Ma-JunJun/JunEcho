using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.Messaging;

using JunEcho.ViewModel.Base;

using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using System;
using System.Diagnostics;

using Win32Library.Common.Core;
using Win32Library.Window;
using Win32Library.WindowTools;

using Windows.Foundation;

using WinUIEx;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace JunEcho.Views.Base
{
    /// <summary>
    /// An empty window that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class BaseWindow : Window
    {
        private readonly BaseWindowVM _ = new();
        private bool _disposed = false;
        private WindowRECT desktopRect = WindowHelper.GetWindowRECT(WindowHelper.GetDesktopWindowHandle());
        private WindowRECT windowRECT;
        private InputWindowWatcher? inputWatcher;
        private WindowRectWatcher? rectWatcher;
        public BaseWindow()
        {
            InitializeComponent();
            windowRECT = WindowHelper.GetWindowRECT(this.GetWindowHandle());
            ExtendsContentIntoTitleBar = true;
            WeakReferenceMessenger.Default.Register<WindowMessage<object>, string>(this, Token.WINDOWN, MessageListenrProc);
            //监听窗口变化函数
            SizeChanged += BaseWindow_SizeChanged;
            //订阅关闭通知，不要真的关闭，而是隐藏。
            AppWindow.Closing += AppWindow_Closing;
            WindowManager.Get(this).IsMinimizable = false;
            WindowManager.Get(this).IsMaximizable = false;
            
            

            //窗口样式改变不可以被聚焦
            WindowHelper.NoActivateWindow(this.GetWindowHandle());
        }


        private void MessageListenrProc(object r, WindowMessage<object> m)
        {
            this.DispatcherQueue.TryEnqueue(() =>
            {
                switch (m.action)
                {
                    case WindowEventType.SHOW:
                        {
                            this.Show();
                            _.IsVisiblity = true; break;
                        }
                    case WindowEventType.HIDE:
                        {
                            AppWindow.Hide(); _.IsVisiblity = false; break;
                        }
                    case WindowEventType.CLOASE:
                        {
                            _disposed = true; this.Close();
                            break;
                        }
                    //吸附模式
                    case WindowEventType.ADSORPTION:
                        {
                            if (inputWatcher == null)
                            {
                                inputWatcher = new();

                            }
                            //开始监听可以吸附的对象。
                            inputWatcher.Start();
                            //可以吸附的对象
                            inputWatcher.OnTextInputEnter += InputWatcher_OnTextInputEnter;
                            //可吸附的对象离开了
                            inputWatcher.OnWindowLeave += InputWatcher_OnWindowLeave;
                            inputWatcher.Blacklist.Add("Explorer.EXE");
                            inputWatcher.Blacklist.Add("系统");
                            inputWatcher.Blacklist.Add("Visual");
                            inputWatcher.Blacklist.Add("Debug");
                            break;
                        }
                    //注销吸附
                    case WindowEventType.UNADSORPTION:
                        {
                            if (inputWatcher != null)
                            {
                                inputWatcher.Stop();
                                if (rectWatcher != null) rectWatcher.Stop();
                            }
                            break;
                        }
                }
            });
        }

        private void InputWatcher_OnWindowLeave(nint arg1, nint arg2)
        {
            if (rectWatcher != null)
            {
                rectWatcher.Stop();
            }
        }

        private void InputWatcher_OnTextInputEnter(nint hwnd, nint phwnd, WindowPoint arg3, WindowRECT arg4)
        {
            if (rectWatcher != null)
            {
                rectWatcher.Stop();
            }
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!this.AppWindow.IsVisible)
                {
                    this.Show();
                }
                Debug.WriteLine("识别到输入焦点！");

                if ((arg4.Right + windowRECT.Width) > desktopRect.Right)
                {
                    this.Move(arg4.Left-windowRECT.Width, arg4.Top);
                    this.AppWindow.Resize(new(windowRECT.Width, arg4.Height));
                }
                else
                {
                    this.Move(arg4.Right, arg4.Top);
                    this.AppWindow.Resize(new(windowRECT.Width, arg4.Height));
                }
            });
            rectWatcher = new(phwnd);
            rectWatcher.Start();
            rectWatcher.OnWindowResized += RectWatcher_OnWindowResized;
            rectWatcher.OnWindowMoved += RectWatcher_OnWindowMoved;
            rectWatcher.OnWindowClosed += RectWatcher_OnWindowClosed;
            rectWatcher.OnWindowMinimized += RectWatcher_OnWindowMinimized;
            rectWatcher.OnWindowMaximized += RectWatcher_OnWindowMaximized;
            rectWatcher.OnWindowRestored += RectWatcher_OnWindowRestored;
            rectWatcher.OnWindowNormalized += RectWatcher_OnWindowNormalized;
        }

        private void RectWatcher_OnWindowNormalized(nint arg1, WindowRECT arg2)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                this.Show();
                if ((arg2.Right + windowRECT.Width) > desktopRect.Right)
                {
                    this.Move(arg2.Left - windowRECT.Width, arg2.Top);
                    this.AppWindow.Resize(new(windowRECT.Width, arg2.Height));
                }
                else
                {
                    this.Move(arg2.Right, arg2.Top);
                    this.AppWindow.Resize(new(windowRECT.Width, arg2.Height));
                }

            });
        }

        private void RectWatcher_OnWindowRestored(nint arg1, WindowRECT arg2)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                this.Show();
                if ((arg2.Right + windowRECT.Width) > desktopRect.Right)
                {
                    this.Move(arg2.Left - windowRECT.Width, arg2.Top);
                    this.AppWindow.Resize(new(windowRECT.Width, arg2.Height));
                }
                else
                {
                    this.Move(arg2.Right, arg2.Top);
                    this.AppWindow.Resize(new(windowRECT.Width, arg2.Height));
                }

            });
        }

        private void RectWatcher_OnWindowMaximized(nint arg1, WindowRECT arg2)
        {
            Debug.WriteLine("窗口被最大化");

            DispatcherQueue.TryEnqueue(() =>
            {
                this.Hide();
            });
        }

        private void RectWatcher_OnWindowMinimized(nint arg1, WindowRECT arg2)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                this.Hide();
            });
        }

        private void RectWatcher_OnWindowClosed(nint obj)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                this.Hide();
            });
        }

        private void RectWatcher_OnWindowMoved(nint arg1, WindowRECT arg2)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if ((arg2.Right + windowRECT.Width) > desktopRect.Right)
                {
                    AppWindow.Move(new (arg2.Left-windowRECT.Width, arg2.Top));
                }
                else
                {
                    AppWindow.Move(new(arg2.Right, arg2.Top));
                  
                }
            });
        }

        private void RectWatcher_OnWindowResized(nint arg1, WindowRECT arg2)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                this.AppWindow.Resize(new(windowRECT.Width,arg2.Height));
                if ((arg2.Right + windowRECT.Width) > desktopRect.Right)
                {
                    AppWindow.Move(new(arg2.Left+windowRECT.Width, arg2.Top));
                }
                else
                {
                    AppWindow.Move(new(arg2.Right, arg2.Top));

                }
            });
        }



        private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            //不能关闭窗口，而是隐藏
            if (!_disposed)
            {
                args.Cancel = true;
                sender.Hide();
                _.IsVisiblity = false;
            }

        }

        private void BaseWindow_SizeChanged(object sender, WindowSizeChangedEventArgs args)
        {
            windowRECT = WindowHelper.GetWindowRECT(this.GetWindowHandle());
            //开启了吸附模式
            if (_.AutoAdsorptionMode)
            {
                //触发了吸附模式的宽度自动进入
                if (args.Size.Width <= _.AutoAdsorptionWidth)
                {
                    //吸附状态更新
                    _.AdsorptionState = true;
                    return;
                }
            }
            //吸附状态更新
            _.AdsorptionState = false;
            return;
        }
    }
}
