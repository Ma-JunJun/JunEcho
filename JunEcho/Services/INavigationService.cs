using CommonModel.Common.Enums;
using JunEcho.Views.Pages;

using Microsoft.UI.Xaml.Controls;

using System;

namespace JunEcho.Services
{
    /// <summary>
    /// Decouples page-type resolution from View code-behind.
    /// </summary>
    public interface INavigationService
    {
        /// <summary>Navigate the given Frame to the page matching the tag name.</summary>
        void NavigateTo(Frame frame, string tagName);

        /// <summary>Navigate the given Frame to the page matching the PageTag enum value.</summary>
        void NavigateTo(Frame frame, PageTag pageTag);

        /// <summary>Get the page Type for a tag name. Returns null when unknown.</summary>
        Type? GetPageType(string tagName);
    }
}
