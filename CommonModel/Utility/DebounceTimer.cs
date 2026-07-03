using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CommonModel.Utility
{
    public class DebounceTimer
    {
        private Timer _timer;
        private readonly int _delayMs;
        private readonly Action _onElapsed;

        public DebounceTimer(int delayMs, Action onElapsed)
        {
            _delayMs = delayMs;
            _onElapsed = onElapsed;
            // 初始化为无限期（不启动）
            _timer = new Timer(_ => onElapsed(), null, Timeout.Infinite, Timeout.Infinite);
        }

        // 续命：重置倒计时
        public void Reset()
        {
            _timer.Change(_delayMs, Timeout.Infinite);
        }

        // 取消（不执行）
        public void Cancel()
        {
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }
}
