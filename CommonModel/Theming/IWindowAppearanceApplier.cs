namespace CommonModel.Theming
{
    /// <summary>
    /// 窗口外观应用入口（Win32 侧实现，主程序窗口调用）。
    /// 实现方：Win32Library（纯 Win32 封装），参数只用 nint 与主题契约类型，不依赖 WinUI。
    /// </summary>
    public interface IWindowAppearanceApplier
    {
        /// <summary>设置窗口整体不透明度（0-1，1 为不透明）。</summary>
        void SetWindowOpacity(nint windowHandle, double opacity);

        /// <summary>设置标题栏/系统背板明暗。</summary>
        void SetImmersiveDarkMode(nint windowHandle, bool enabled);

        /// <summary>设置窗口圆角偏好。</summary>
        void SetWindowCornerPreference(nint windowHandle, double cornerRadius);

        /// <summary>应用系统背板（亚克力/云母等）。</summary>
        void ApplyBackdrop(nint windowHandle, ThemeSurfaceKind surface, string? tintColor, bool darkMode);

        /// <summary>把 DWM 边框扩展到客户区（无边框窗口用）。</summary>
        void ExtendFrameIntoClientArea(nint windowHandle);
    }
}
