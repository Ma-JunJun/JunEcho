using CommunityToolkit.Mvvm.ComponentModel;

namespace JunEcho.Services.Impl
{
    internal partial class AdsorptionSettings : ObservableObject, IAdsorptionSettings
    {
        [ObservableProperty]
        private bool _autoAdsorptionMode = true;

        [ObservableProperty]
        private bool _adsorptionState;
    }
}


