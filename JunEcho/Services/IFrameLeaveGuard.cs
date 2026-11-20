namespace JunEcho.Services
{
    /// <summary>
    /// 页面可选的离开守卫。窗口外壳在隐藏/关闭前询问当前页面，
    /// 未实现该接口的页面一律视为可以直接离开。
    /// </summary>
    public interface IFrameLeaveGuard
    {
        /// <summary>询问是否允许离开；返回 false 表示中止本次隐藏/关闭。</summary>
        System.Threading.Tasks.Task<bool> TryLeaveAsync();
    }
}
