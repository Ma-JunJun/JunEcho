using System.Runtime.Versioning;

using CommonModel.Theming;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Win32Library.Window
{
    /// <summary>
    /// 窗口外观的纯 Win32 封装：整体不透明度、DWM 系统背板、圆角偏好、
    /// 标题栏明暗与边框扩展。只依赖 CommonModel.Theming 契约类型，不依赖 WinUI。
    /// </summary>
    [SupportedOSPlatform("windows10.0.14393")]
    public sealed class WindowAppearanceHelper : IWindowAppearanceApplier
    {
        // DwmSetWindowAttribute 属性号（Windows SDK dwmapi.h）
        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmWindowCornerPreference = 33;
        private const int DwmSystemBackdropType = 38;

        // DWM_WINDOW_CORNER_PREFERENCE
        private const int DwmCornerDefault = 0;
        private const int DwmCornerRoundSmall = 3;
        private const int DwmCornerRound = 2;

        // DWM_SYSTEMBACKDROP_TYPE
        private const int DwmBackdropNone = 1;
        private const int DwmBackdropMainWindow = 2;
        private const int DwmBackdropTransientWindow = 3;

        private nint _hwnd;
        private bool _hasDarkMode;
        private bool _lastDarkMode;
        private bool _hasCorner;
        private int _lastCorner;
        private bool _hasBackdrop;
        private int _lastBackdrop;
        private bool _frameExtended;

        // ---- DWM 属性薄封装契约 ----
        // 1) payload 恒为 4 字节：cbAttribute 固定传 sizeof(int)，0xFFFFFFFE 用 -2 承载（位型相同）；
        // 2) 一律返回 HRESULT、绝不抛异常：Win10 上设置 34 号可能返回 E_INVALIDARG，由调用方忽略；
        // 3) 不校验属性号枚举，避免 CsWin32 元数据缺项导致静默失效；
        // 4) 不做可变参数/泛型。
        private const int DwmCloakedAttribute = 13;
        private const int DwmBorderColorAttribute = 34;

        /// <summary>设置窗口 cloaked 状态（true 隐藏于合成器）。返回 HRESULT，调用方可忽略。</summary>
        public static unsafe int SetDwmCloak(nint windowHandle, bool cloaked)
        {
            int value = cloaked ? 1 : 0;
            return PInvoke.DwmSetWindowAttribute((HWND)windowHandle,
                (DWMWINDOWATTRIBUTE)DwmCloakedAttribute, &value, sizeof(int));
        }

        /// <summary>去掉 DWM 的 1px 系统描边。返回 HRESULT；不支持该属性的系统返回 E_INVALIDARG，调用方忽略即可。</summary>
        public static unsafe int SetDwmBorderColorNone(nint windowHandle)
        {
            int value = unchecked((int)0xFFFFFFFE);
            return PInvoke.DwmSetWindowAttribute((HWND)windowHandle,
                (DWMWINDOWATTRIBUTE)DwmBorderColorAttribute, &value, sizeof(int));
        }

        /// <summary>
        /// 读取 DWM 整型属性，仅用于诊断：返回 HRESULT，不支持 Get 的属性（如 34 号）返回非 0，
        /// 不抛异常，由调用方打印 n/a。
        /// </summary>
        public static unsafe int GetDwmIntAttribute(nint windowHandle, int attribute, out int value)
        {
            int local = 0;
            var hr = PInvoke.DwmGetWindowAttribute((HWND)windowHandle,
                (DWMWINDOWATTRIBUTE)attribute, &local, sizeof(int));
            value = local;
            return hr;
        }

        /// <summary>设置整窗不透明度（0-1）；等于 1 时移除分层窗口，避免常驻合成开销。</summary>
        public void SetWindowOpacity(nint windowHandle, double opacity)
        {
            if (windowHandle == 0)
            {
                return;
            }

            var hwnd = (HWND)windowHandle;
            double value = Math.Clamp(opacity, 0d, 1d);
            int exStyle = PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            bool layered = ((WINDOW_EX_STYLE)exStyle & WINDOW_EX_STYLE.WS_EX_LAYERED) != 0;

            if (value >= 0.999d)
            {
                if (!layered)
                {
                    return;
                }

                PInvoke.SetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE,
                    exStyle & ~(int)WINDOW_EX_STYLE.WS_EX_LAYERED);
                PInvoke.SetWindowPos(hwnd, default, 0, 0, 0, 0,
                    SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                    SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
                return;
            }

            if (!layered)
            {
                PInvoke.SetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE,
                    exStyle | (int)WINDOW_EX_STYLE.WS_EX_LAYERED);
            }

            byte alpha = (byte)Math.Round(value * 255d);
            PInvoke.SetLayeredWindowAttributes(hwnd, default, alpha, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        }

        /// <summary>设置标题栏/系统背板明暗，值未变化时跳过。</summary>
        public unsafe void SetImmersiveDarkMode(nint windowHandle, bool enabled)
        {
            if (windowHandle == 0)
            {
                return;
            }

            ResetStateFor(windowHandle);
            if (_hasDarkMode && _lastDarkMode == enabled)
            {
                return;
            }

            int value = enabled ? 1 : 0;
            PInvoke.DwmSetWindowAttribute((HWND)windowHandle, (DWMWINDOWATTRIBUTE)DwmUseImmersiveDarkMode,
                &value, sizeof(int));
            _lastDarkMode = enabled;
            _hasDarkMode = true;
        }

        /// <summary>
        /// 设置窗口圆角偏好。DWM 只支持离散档位：
        /// 不传圆角时保持系统默认，较小圆角用 RoundSmall，其余用 Round。值未变化时跳过。
        /// </summary>
        public unsafe void SetWindowCornerPreference(nint windowHandle, double cornerRadius)
        {
            if (windowHandle == 0)
            {
                return;
            }

            ResetStateFor(windowHandle);
            int preference = cornerRadius <= 0d
                ? DwmCornerDefault
                : cornerRadius <= 4d ? DwmCornerRoundSmall : DwmCornerRound;
            if (_hasCorner && _lastCorner == preference)
            {
                return;
            }

            PInvoke.DwmSetWindowAttribute((HWND)windowHandle, (DWMWINDOWATTRIBUTE)DwmWindowCornerPreference,
                &preference, sizeof(int));
            _lastCorner = preference;
            _hasCorner = true;
        }

        /// <summary>
        /// 应用系统背板类型。纯色/图片/渐变/透明都要先关闭 DWM 背板，让内容画刷可见；
        /// 亚克力与云母使用对应系统背板。tintColor 由 WinUI 侧内容画刷着色，DWM 不支持单独指定。
        /// 背板类型未变化时跳过。
        /// </summary>
        public unsafe void ApplyBackdrop(nint windowHandle, ThemeSurfaceKind surface, string? tintColor, bool darkMode)
        {
            if (windowHandle == 0)
            {
                return;
            }

            ResetStateFor(windowHandle);
            int backdrop = surface switch
            {
                ThemeSurfaceKind.Acrylic => DwmBackdropTransientWindow,
                ThemeSurfaceKind.Mica => DwmBackdropMainWindow,
                _ => DwmBackdropNone
            };

            if (!_hasBackdrop || _lastBackdrop != backdrop)
            {
                PInvoke.DwmSetWindowAttribute((HWND)windowHandle, (DWMWINDOWATTRIBUTE)DwmSystemBackdropType,
                    &backdrop, sizeof(int));
                _lastBackdrop = backdrop;
                _hasBackdrop = true;
            }

            SetImmersiveDarkMode(windowHandle, darkMode);
        }

        /// <summary>把 DWM 边框扩展到整个客户区，每窗口只执行一次。</summary>
        public void ExtendFrameIntoClientArea(nint windowHandle)
        {
            if (windowHandle == 0)
            {
                return;
            }

            ResetStateFor(windowHandle);
            if (_frameExtended)
            {
                return;
            }

            var margins = new MARGINS
            {
                cxLeftWidth = -1,
                cxRightWidth = -1,
                cyTopHeight = -1,
                cyBottomHeight = -1
            };
            PInvoke.DwmExtendFrameIntoClientArea((HWND)windowHandle, margins);
            _frameExtended = true;
        }

        /// <summary>句柄变化时清空缓存状态，避免把上一个窗口的设置套到新窗口。</summary>
        private void ResetStateFor(nint windowHandle)
        {
            if (_hwnd == windowHandle)
            {
                return;
            }

            _hwnd = windowHandle;
            _hasDarkMode = false;
            _lastDarkMode = false;
            _hasCorner = false;
            _lastCorner = 0;
            _hasBackdrop = false;
            _lastBackdrop = 0;
            _frameExtended = false;
        }
    }
}
