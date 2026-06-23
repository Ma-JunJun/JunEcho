using Microsoft.UI.Dispatching;

using System;

namespace JunEcho.Services
{
    /// <summary>
    /// Abstracts UI-thread dispatching so ViewModels don't depend on DispatcherQueue directly.
    /// </summary>
    public interface IDispatcherService
    {
        void TryEnqueue(Action action);
    }

    internal class DispatcherService : IDispatcherService
    {
        private readonly DispatcherQueue _queue;

        public DispatcherService()
        {
            _queue = DispatcherQueue.GetForCurrentThread();
        }

        public void TryEnqueue(Action action) => _queue.TryEnqueue(() => action());
    }
}
