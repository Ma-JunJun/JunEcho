using JunEcho.Model.Entities;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

using System;
using System.Collections.Generic;

using Win32Library.Common.Core;
using Win32Library.Window;

namespace JunEcho.Services
{
    /// <summary>
    /// Manages window adsorption: monitors input focus and repositions the window to follow the target.
    /// </summary>
    public interface IWindowAdsorptionService : IDisposable
    {
        /// <summary>
        /// Attach to a Window. Must be called once before Start().
        /// </summary>
        void Attach(Window window, AppWindow appWindow);

        /// <summary>Start monitoring input focus.</summary>
        void Start();

        /// <summary>Stop monitoring.</summary>
        void Stop();

        /// <summary>Notify that the window rect has changed.</summary>
        void UpdateWindowRect();

        /// <summary>Whether adsorption monitoring is active.</summary>
        bool IsActive { get; }

        /// <summary>Current adsorption window rectangle.</summary>
        WindowRECT WindowRect { get; }

        /// <summary>
        /// Current active target information (set when focus enters a text input, cleared on leave).
        /// Other pages can observe this to react to the target window.
        /// </summary>
        AdsorptionTargetInfo? ActiveTarget { get; }

        /// <summary>Fired when text input focus enters a monitored target window.</summary>
        event Action<AdsorptionTargetInfo>? TargetEntered;

        /// <summary>Fired when text input focus leaves the target window.</summary>
        event Action? TargetLeft;

        /// <summary>Raised when visibility should change. true = show, false = hide.</summary>
        event Action<bool>? VisibilityChanged;

        /// <summary>Whitelist patterns for window titles/process names.</summary>
        HashSet<string> Whitelist { get; }

        /// <summary>Blacklist patterns (excludes Explorer/System/Visual/Debug by default).</summary>
        HashSet<string> Blacklist { get; }
    }
}





