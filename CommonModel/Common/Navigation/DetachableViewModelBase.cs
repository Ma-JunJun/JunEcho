using CommunityToolkit.Mvvm.ComponentModel;

using System.Threading;

namespace CommonModel.Common.Navigation
{
    /// <summary>
    /// 需要退订的 ViewModel 基类：保证 <see cref="Detach"/> 只真正执行一次。
    /// <para>派生类把退订逻辑写在 <see cref="OnDetach"/> 里，不要重写 <see cref="Detach"/>。</para>
    /// </summary>
    public abstract class DetachableViewModelBase : ObservableObject, IDetachable
    {
        private int _detached;

        /// <summary>是否已经执行过退订。</summary>
        public bool IsDetached => Volatile.Read(ref _detached) != 0;

        /// <summary>幂等退订：第一次调用执行 <see cref="OnDetach"/>，之后直接返回。</summary>
        public void Detach()
        {
            if (Interlocked.Exchange(ref _detached, 1) != 0)
            {
                return;
            }

            OnDetach();
        }

        /// <summary>实际退订逻辑，只会被执行一次。</summary>
        protected abstract void OnDetach();
    }
}
