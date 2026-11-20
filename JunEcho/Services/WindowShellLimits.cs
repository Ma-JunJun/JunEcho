namespace JunEcho.Services
{
    /// <summary>窗口外壳的统一尺寸约束（DIP）。</summary>
    public static class WindowShellLimits
    {
        /// <summary>主窗口宽度上限，避免吸附后窗口过宽。</summary>
        public const double MaxWidthDip = 600d;

        /// <summary>主窗口宽度下限，避免窗口被压到无法操作。</summary>
        public const double MinWidthDip = 300d;
    }
}
