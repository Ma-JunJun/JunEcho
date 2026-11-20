using CommunityToolkit.Mvvm.ComponentModel;

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;

using System;

namespace JunEcho.Model.Entities
{
    public partial class ResultMessage : ObservableObject
    {
        [ObservableProperty]
        private string messageTitle = string.Empty;

        [ObservableProperty]
        private string messageContent = string.Empty;

        [ObservableProperty]
        private bool isMessageOpen;

        [ObservableProperty]
        private InfoBarSeverity messageSeverity = InfoBarSeverity.Success;

        private DispatcherQueue? _dispatcherQueue;
        private DispatcherQueueTimer? _autoCloseTimer;
        private int _timerGeneration;

        /// <summary>
        /// 显示消息提示。成功 3 秒、信息 4 秒、警告 5 秒后自动关闭；
        /// 错误保留到用户手动关闭。新提示会重置上一条的计时。
        /// </summary>
        public void ShowMessage(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Success)
        {
            MessageTitle = title;
            MessageContent = message;
            MessageSeverity = severity;
            IsMessageOpen = true;

            var seconds = severity switch
            {
                InfoBarSeverity.Error => 0,
                InfoBarSeverity.Warning => 5,
                InfoBarSeverity.Informational => 4,
                _ => 3
            };
            StartAutoClose(seconds);
        }

        /// <summary>用户手动关闭时取消计时，避免稍后再次触发关闭。</summary>
        partial void OnIsMessageOpenChanged(bool value)
        {
            if (!value)
            {
                CancelAutoClose();
            }
        }

        private void StartAutoClose(int seconds)
        {
            CancelAutoClose();
            if (seconds <= 0)
            {
                return;
            }

            _dispatcherQueue ??= DispatcherQueue.GetForCurrentThread();
            if (_dispatcherQueue is null)
            {
                return;
            }

            var generation = ++_timerGeneration;
            var timer = _dispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(seconds);
            timer.IsRepeating = false;
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (generation != _timerGeneration)
                {
                    return;
                }

                IsMessageOpen = false;
            };
            _autoCloseTimer = timer;
            timer.Start();
        }

        private void CancelAutoClose()
        {
            _timerGeneration++;
            if (_autoCloseTimer is null)
            {
                return;
            }

            _autoCloseTimer.Stop();
            _autoCloseTimer = null;
        }
    }
}
