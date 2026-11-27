using CommonModel.Common.Enums;
using CommonModel.Common.Messages;
using CommonModel.Common.Tokens;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

using JunEcho.Services;

using Microsoft.UI.Xaml;

using System;

namespace JunEcho.ViewModel.Base
{
    public partial class BaseWindowVM : ObservableObject
    {
        private readonly IAdsorptionSettings _settings;
        private bool _detached;

        // Two adsorption properties delegate to the shared settings singleton.
        // BaseWindow.xaml.cs bindings and SetAdsorptionStateCommand continue to work.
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
            _settings.PropertyChanged += OnSettingsPropertyChanged;
        }

        // 具名处理器：窗口关闭时可退订，匿名 lambda 无法解除。
        private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is null) return;
            switch (e.PropertyName)
            {
                case nameof(IAdsorptionSettings.AutoAdsorptionMode):
                    OnPropertyChanged(nameof(AutoAdsorptionMode));
                    break;
                case nameof(IAdsorptionSettings.AdsorptionState):
                    OnPropertyChanged(nameof(AdsorptionState));
                    OnAdsorptionStateChanged(_settings.AdsorptionState); // messenger
                    break;
            }
        }

        /// <summary>窗口关闭时调用：解除共享设置的订阅并清空托盘事件；重复调用无副作用。</summary>
        internal void Detach()
        {
            if (_detached)
            {
                return;
            }

            _detached = true;
            _settings.PropertyChanged -= OnSettingsPropertyChanged;
            TrayShowRequested = null;
            TraySettingsRequested = null;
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

        /// <summary>托盘图标左键：请求外壳显示并激活窗口。</summary>
        internal event Action? TrayShowRequested;

        /// <summary>托盘菜单“设置”：请求外壳显示窗口后再通知导航方。</summary>
        internal event Action? TraySettingsRequested;

        [RelayCommand]
        private void TaskLeftClick()
        {
            TrayShowRequested?.Invoke();
        }

        [RelayCommand]
        private void TaskSettingClick()
        {
            TraySettingsRequested?.Invoke();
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


