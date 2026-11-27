namespace CommonModel.Common.Navigation
{
    /// <summary>
    /// 导航宿主的抽象：UI 侧由 Frame 适配，测试侧用假宿主。
    /// 只暴露“当前内容”的读写，导航层不依赖具体控件。
    /// </summary>
    public interface IContentHost
    {
        /// <summary>当前承载的内容；替换即完成一次页面切换。</summary>
        object? Content { get; set; }
    }

    /// <summary>
    /// 页面把自身 ViewModel 暴露给导航层，用于换页后的退订。
    /// <para>页面订阅事件时必须 Loaded/Unloaded 成对挂接与解除；
    /// Unloaded 只解事件、收对话框、停页面计时器，**不得清空 ViewModel 的数据**
    /// （数据归 VM，换页会新建页面与 VM）。</para>
    /// <para>ViewModel 的退订只由导航器调用，页面不得调用 <c>ViewModel.Detach</c>。</para>
    /// <para>内容替换失败回滚时，导航层会把**同一个旧页实例**重新挂回宿主，
    /// 因此不保证旧页 Unloaded 里的清理可逆。</para>
    /// </summary>
    public interface IPageViewModelHost
    {
        /// <summary>页面注入的 ViewModel；页面生命周期内不得置空。</summary>
        object? ViewModel { get; }
    }
}
