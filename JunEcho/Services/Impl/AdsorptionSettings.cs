using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace JunEcho.Services.Impl
{
    internal sealed class AdsorptionSettings : IAdsorptionSettings
    {
        private int _autoAdsorptionWidth = 400;
        private bool _autoAdsorptionMode = true;
        private bool _adsorptionState;

        public int AutoAdsorptionWidth
        {
            get => _autoAdsorptionWidth;
            set { if (_autoAdsorptionWidth != value) { _autoAdsorptionWidth = value; Notify(); } }
        }

        public bool AutoAdsorptionMode
        {
            get => _autoAdsorptionMode;
            set { if (_autoAdsorptionMode != value) { _autoAdsorptionMode = value; Notify(); } }
        }

        public bool AdsorptionState
        {
            get => _adsorptionState;
            set { if (_adsorptionState != value) { _adsorptionState = value; Notify(); } }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Notify([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
