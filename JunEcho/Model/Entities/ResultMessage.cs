using CommunityToolkit.Mvvm.ComponentModel;

using JunEcho.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;

using System;

namespace JunEcho.Model.Entities
{
    /// <summary>
    /// 页面提示的过渡适配器。
    /// 迁移期各页面仍调用 <see cref="ShowMessage"/>，内部统一转发到 <see cref="INotificationService"/>，
    /// 自身不再驱动页面上的 InfoBar —— 这样无论调用点是否已改，每条消息都只会出现一次，
    /// 不会出现"通知窗 + 页面 InfoBar"的双份提示。
    /// 页面线逐个页面替换后，本类与页面 InfoBar 一并删除。
    /// </summary>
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

        /// <summary>
        /// 显示消息提示。已改为转发到统一通知服务；服务不可用时才退回原来的页面内 InfoBar 行为。
        /// </summary>
        public void ShowMessage(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Success)
        {
            var notification = ResolveNotification();

            if (notification is null)
            {
                // 服务不存在（例如单页测试台）时保留原行为，避免提示彻底丢失。
                MessageTitle = title;
                MessageContent = message;
                MessageSeverity = severity;
                IsMessageOpen = true;
                return;
            }

            notification.Show(ToLevel(severity), message, string.IsNullOrWhiteSpace(title) ? null : title);
        }

        private static INotificationService? ResolveNotification()
        {
            try
            {
                return App.Current?.Services.GetService<INotificationService>();
            }
            catch (InvalidOperationException)
            {
                // 应用尚未初始化或容器已释放（ObjectDisposedException 也属于此类）。
                return null;
            }
        }

        private static NoticeLevel ToLevel(InfoBarSeverity severity)
        {
            return severity switch
            {
                InfoBarSeverity.Error => NoticeLevel.Error,
                InfoBarSeverity.Warning => NoticeLevel.Warning,
                InfoBarSeverity.Informational => NoticeLevel.Info,
                _ => NoticeLevel.Success
            };
        }
    }
}
