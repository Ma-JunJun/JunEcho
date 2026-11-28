using CommonModel.Common.Navigation;

using Microsoft.UI.Xaml.Controls;

using System;

namespace JunEcho.Navigation
{
    /// <summary>
    /// <see cref="IContentHost"/> 的 <see cref="Frame"/> 适配器。
    /// <para>全仓库唯一允许写 <c>frame.Content</c> 的位置；导航层只依赖 <see cref="IContentHost"/>，
    /// 不直接接触具体控件。</para>
    /// </summary>
    public sealed class FrameContentHost : IContentHost
    {
        private readonly Frame _frame;

        public FrameContentHost(Frame frame)
        {
            _frame = frame ?? throw new ArgumentNullException(nameof(frame));
        }

        /// <summary>当前承载的内容；替换即完成一次页面切换。</summary>
        public object? Content
        {
            get => _frame.Content;
            set => _frame.Content = value;
        }
    }
}
