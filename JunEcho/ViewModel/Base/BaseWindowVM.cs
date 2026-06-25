using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Services;

using Microsoft.UI.Xaml;

namespace JunEcho.ViewModel.Base
{
    internal partial class BaseWindowVM : ObservableObject
    {
        private readonly IAdsorptionSettings _settings;

        // Three adsorption properties delegate to the shared settings singleton.
        // BaseWindow.xaml.cs bindings and SetAdsorptionStateCommand continue to work.
        public int AutoAdsorptionWidth
        {
            get => _settings.AutoAdsorptionWidth;
            set => _settings.AutoAdsorptionWidth = value;
        }

        public bool AutoAdsorptionMode
        {
            get => _settings.AutoAdsorptionMode;
            set => _settings.AutoAdsorptionMode = value;
        }

        public bool AdsorptionState
        {
            get => _settings.AdsorptionState;
            set => _settings.AdsorptionState = value;
        }

        [ObservableProperty]
        private bool _isVisiblity = true;

        [RelayCommand]
        private void SetAdsorptionState(bool value)
        {
            _settings.AdsorptionState = value;
        }

        public BaseWindowVM(IAdsorptionSettings settings)
        {
            _settings = settings;

            // Forward INPC for the three delegated properties so bindings stay alive
            _settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName is null) return;
                switch (e.PropertyName)
                {
                    case nameof(IAdsorptionSettings.AutoAdsorptionWidth):
                        OnPropertyChanged(nameof(AutoAdsorptionWidth));
                        break;
                    case nameof(IAdsorptionSettings.AutoAdsorptionMode):
                        OnPropertyChanged(nameof(AutoAdsorptionMode));
                        break;
                    case nameof(IAdsorptionSettings.AdsorptionState):
                        OnPropertyChanged(nameof(AdsorptionState));
                        OnAdsorptionStateChanged(_settings.AdsorptionState); // messenger
                        break;
                }
            };
        }

        private void OnAdsorptionStateChanged(bool value)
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


