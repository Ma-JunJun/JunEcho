using System;

using Microsoft.UI.Dispatching;

namespace JunEcho.Threading
{
    /// <summary>
    /// 线程切换的唯一入口：队列为空不执行；已在 UI 线程直接执行；否则入队。
    /// </summary>
    public static class UiThread
    {
        /// <summary>取当前线程的 UI 队列；不在 UI 线程或队列未就绪时返回 null。</summary>
        public static DispatcherQueue? Capture() => DispatcherQueue.GetForCurrentThread();

        /// <summary>
        /// 把动作送到指定队列执行。
        /// 队列为空返回 false 且不执行；已在 UI 线程直接执行并返回 true；否则返回是否入队成功。
        /// </summary>
        public static bool TryInvoke(DispatcherQueue? queue, Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (queue is null)
            {
                return false;
            }

            if (queue.HasThreadAccess)
            {
                action();
                return true;
            }

            return queue.TryEnqueue(() => action());
        }

        /// <summary>
        /// 按优先级把动作排进队列，始终不同步执行（用于需要让出一轮消息循环的场景）。
        /// 队列为空或入队失败时退化为直接执行；返回 true 表示已入队，false 表示已直接执行。
        /// 动作抛出的异常照常向上传播，不吞掉。
        /// </summary>
        public static bool TryPost(DispatcherQueue? queue, DispatcherQueuePriority priority, Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (queue is null)
            {
                action();
                return false;
            }

            if (queue.TryEnqueue(priority, () => action()))
            {
                return true;
            }

            action();
            return false;
        }
    }
}
