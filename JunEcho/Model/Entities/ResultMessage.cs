using CommunityToolkit.Mvvm.ComponentModel;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;
using System.Text;

namespace JunEcho.Model.Entities
{
    public partial class ResultMessage:ObservableObject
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
        /// 显示消息提示
        /// </summary>
        public void ShowMessage(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Success)
        {
            MessageTitle = title;
            MessageContent = message;
            MessageSeverity = severity;
            IsMessageOpen = true;
        }
    }
}
