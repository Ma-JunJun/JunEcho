using CommunityToolkit.Mvvm.ComponentModel;

namespace JunEcho.Services.Impl
{
    internal partial class AdsorptionSettings : ObservableObject, IAdsorptionSettings
    {
        [ObservableProperty]
        private int _autoAdsorptionWidth = 400;

        [ObservableProperty]
        private bool _autoAdsorptionMode = true;

        [ObservableProperty]
        private bool _adsorptionState;
    }
}


