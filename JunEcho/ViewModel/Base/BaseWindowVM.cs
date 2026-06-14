using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using Windows.UI.Core;
using Windows.UI.Popups;
using Win32Library.WindowTools;
using System.Collections.Generic;
using Windows.UI.Notifications;
using System.Threading;
using Win32Library.Common.Core;
using Win32Library.Window;

namespace JunEcho.ViewModel.Base
{
    internal partial class BaseWindowVM : ObservableObject
    {
        [ObservableProperty]
        private int autoAdsorptionWidth = WindowHelper.GetCalculateWindowDPI(400);
        [ObservableProperty]
        private bool autoAdsorptionMode = true;
        [ObservableProperty]
        private bool adsorptionState = false;
        [ObservableProperty]
        private bool isVisiblity = true;

        partial void OnAdsorptionStateChanged(bool value)
        {
            if(value)
            {
                WeakReferenceMessenger.Default.Send(new WindowMessage<object>(WindowEventType.ADSORPTION), Token.WINDOWN);
                return;
            }
            WeakReferenceMessenger.Default.Send(new WindowMessage<object>(WindowEventType.UNADSORPTION), Token.WINDOWN);
        }


        [RelayCommand]
        private void TaskLeftClick()
        {
            if(!IsVisiblity)
            {
                WeakReferenceMessenger.Default.Send(new WindowMessage<object>(WindowEventType.SHOW), Token.WINDOWN);
            }
            IsVisiblity = true;
        }


        [RelayCommand]
        private void TaskSettingClick()
        {
            if (!IsVisiblity)
            {
                WeakReferenceMessenger.Default.Send(new WindowMessage<object>(WindowEventType.SHOW), Token.WINDOWN);

            }
            IsVisiblity = true;
        } 

        [RelayCommand]
        private void TaskExitClick()
        {
            WeakReferenceMessenger.Default.Send(new WindowMessage<object>(WindowEventType.CLOASE), Token.WINDOWN);
        }
    }
}
