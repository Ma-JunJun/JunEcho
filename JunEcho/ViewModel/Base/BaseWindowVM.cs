using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

using Microsoft.UI.Xaml;

namespace JunEcho.ViewModel.Base
{
    internal partial class BaseWindowVM : ObservableObject
    {
        [ObservableProperty]
        private int autoAdsorptionWidth = 400;

        [ObservableProperty]
        private bool autoAdsorptionMode = true;

        [ObservableProperty]
        private bool adsorptionState;

        [ObservableProperty]
        private bool isVisiblity = true;

        partial void OnAdsorptionStateChanged(bool value)
        {
            if (value)
            {
                WeakReferenceMessenger.Default.Send(
                    new WindowMessage<object>(WindowEventType.ADSORPTION), Token.WINDOWN);
                return;
            }
            WeakReferenceMessenger.Default.Send(
                new WindowMessage<object>(WindowEventType.UNADSORPTION), Token.WINDOWN);
        }

        [RelayCommand]
        private void SetAdsorptionState(bool value)
        {
            AdsorptionState = value;
        }

        [RelayCommand]
        private void TaskLeftClick()
        {
            if (!IsVisiblity)
            {
                WeakReferenceMessenger.Default.Send(
                    new WindowMessage<object>(WindowEventType.SHOW), Token.WINDOWN);
            }
            IsVisiblity = true;
        }

        [RelayCommand]
        private void TaskSettingClick()
        {
            if (!IsVisiblity)
            {
                WeakReferenceMessenger.Default.Send(
                    new WindowMessage<object>(WindowEventType.SHOW), Token.WINDOWN);
            }
            IsVisiblity = true;
        }

        [RelayCommand]
        private void TaskExitClick()
        {
            WeakReferenceMessenger.Default.Send(
                new WindowMessage<object>(WindowEventType.CLOASE), Token.WINDOWN);
            Application.Current.Exit();
        }
    }
}
