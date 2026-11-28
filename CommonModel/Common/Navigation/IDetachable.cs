namespace CommonModel.Common.Navigation
{
    /// <summary>
    /// 由页面导航层调用的退订契约，页面与 ViewModel 都实现，但职责严格分工：
    /// <list type="bullet">
    /// <item>
    /// 页面（页级资源）：只释放页面自己创建/订阅的东西，例如页面级视图事件、计时器；
    /// 声明式主题作用域由 <c>ThemeScope</c> 管理，不需要页面手动释放。
    /// <b>不得调用 <c>ViewModel.Detach</c></b>，也不得清 VM 的数据。
    /// 必须幂等、不抛异常，并且可以在“从未 Loaded”和“已 Unloaded”两种状态下各调用一次。
    /// </item>
    /// <item>
    /// ViewModel：清理自身数据与订阅；<b>只由 <c>PageNavigator</c> 调用</b>（在页级 Detach 之后），
    /// 页面代码不得调用。必须在 UI 线程执行，且幂等。
    /// </item>
    /// </list>
    /// 页面不得依赖 <c>Unloaded</c> 做可逆清理；页级退订统一由导航器在换页/回收时调用 <see cref="Detach"/>。
    /// 内容替换失败回滚时会复用同一个页面实例，此时旧页不会经过 Detach。
    /// </summary>
    public interface IDetachable
    {
        /// <summary>解除全部订阅；第二次调用不得产生任何效果。</summary>
        void Detach();
    }
}
