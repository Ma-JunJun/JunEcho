using System.ComponentModel;

namespace JunEcho.Services
{
    /// <summary>
    /// App-global adsorption settings shared across pages.
    /// Focused contract — only the two properties other pages need.
    /// Registered as singleton.
    /// </summary>
    public interface IAdsorptionSettings : INotifyPropertyChanged
    {
        bool AutoAdsorptionMode { get; set; }
        bool AdsorptionState { get; set; }
    }
}


