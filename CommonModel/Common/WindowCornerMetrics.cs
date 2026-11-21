namespace CommonModel.Common
{
    /// <summary>
    /// 窗口外观相关的统一度量。
    /// </summary>
    public static class WindowCornerMetrics
    {
        /// <summary>
        /// 系统窗口圆角下限（DIP）。底层取值低于该值时，DWM 使用小圆角；
        /// 浮窗与通知窗不得再各自写死 8。
        /// </summary>
        public const double MinimumCornerRadius = 8d;
    }
}
