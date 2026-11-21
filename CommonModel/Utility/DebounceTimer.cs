using System;
using System.Threading;
using System.Threading.Tasks;

namespace CommonModel.Utility
{
    /// <summary>
    /// 可重置的延迟执行计时器。线程安全；Dispose 后不再触发回调。
    /// <para>同步回调与异步回调二选一：异步重载会在下一次触发时取消上一次尚未完成的执行。</para>
    /// </summary>
    public sealed class DebounceTimer : IDisposable
    {
        private readonly int _delayMs;
        private readonly Action? _onElapsed;
        private readonly Func<CancellationToken, Task>? _onElapsedAsync;
        private readonly CancellationToken _cancellationToken;
        private readonly object _sync = new();
        private Timer? _timer;
        private CancellationTokenRegistration _cancellationRegistration;
        private CancellationTokenSource? _executionCts;
        private bool _disposed;

        public DebounceTimer(int delayMs, Action onElapsed)
            : this(delayMs, onElapsed, CancellationToken.None)
        {
        }

        public DebounceTimer(int delayMs, Action onElapsed, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(delayMs);
            ArgumentNullException.ThrowIfNull(onElapsed);

            _delayMs = delayMs;
            _onElapsed = onElapsed;
            _cancellationToken = cancellationToken;
            _timer = new Timer(OnTick, null, Timeout.Infinite, Timeout.Infinite);

            if (cancellationToken.CanBeCanceled)
            {
                _cancellationRegistration = cancellationToken.Register(
                    static state => ((DebounceTimer)state!).Cancel(),
                    this);
            }
        }

        public DebounceTimer(int delayMs, Func<CancellationToken, Task> onElapsed)
            : this(delayMs, onElapsed, CancellationToken.None)
        {
        }

        public DebounceTimer(
            int delayMs,
            Func<CancellationToken, Task> onElapsed,
            CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(delayMs);
            ArgumentNullException.ThrowIfNull(onElapsed);

            _delayMs = delayMs;
            _onElapsedAsync = onElapsed;
            _cancellationToken = cancellationToken;
            _timer = new Timer(OnTick, null, Timeout.Infinite, Timeout.Infinite);

            if (cancellationToken.CanBeCanceled)
            {
                _cancellationRegistration = cancellationToken.Register(
                    static state => ((DebounceTimer)state!).Cancel(),
                    this);
            }
        }

        /// <summary>续命：重置倒计时。已释放或令牌已取消时不生效。</summary>
        public void Reset()
        {
            lock (_sync)
            {
                if (_disposed || _cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                _timer?.Change(_delayMs, Timeout.Infinite);
            }
        }

        /// <summary>取消本次待执行的回调（不释放实例）。</summary>
        public void Cancel()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _timer?.Change(Timeout.Infinite, Timeout.Infinite);
            }
        }

        /// <summary>停止计时并释放资源；之后 Reset 不再生效，正在执行的异步回调会被取消。</summary>
        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _timer?.Dispose();
                _timer = null;
                _executionCts?.Cancel();
                _executionCts?.Dispose();
                _executionCts = null;
                _cancellationRegistration.Dispose();
            }
        }

        private void OnTick(object? state)
        {
            if (_onElapsedAsync is null)
            {
                lock (_sync)
                {
                    if (_disposed || _cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                }

                _onElapsed?.Invoke();
                return;
            }

            CancellationTokenSource executionCts;
            lock (_sync)
            {
                if (_disposed || _cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                // 新的触发取消上一次尚未完成的执行。
                _executionCts?.Cancel();
                _executionCts?.Dispose();
                _executionCts = CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken);
                executionCts = _executionCts;
            }

            _ = InvokeAsync(executionCts.Token);
        }

        private async Task InvokeAsync(CancellationToken token)
        {
            try
            {
                await _onElapsedAsync!(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // 被新触发或 Dispose 取消，属预期。
            }
            catch
            {
                // 后台回调异常不应淹没计时器线程。
            }
        }
    }
}
