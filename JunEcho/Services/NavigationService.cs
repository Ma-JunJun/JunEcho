using JunEcho.Views.Pages;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;

namespace JunEcho.Services
{
    /// <summary>
    /// Maps tag-name strings to page Types, consolidating navigation logic
    /// that was previously scattered across MainPage.xaml.cs switch statements.
    /// </summary>
    public sealed class NavigationService : INavigationService
    {
        private static readonly Dictionary<string, Type> _pageMap = new()
        {
            ["custom"]    = typeof(ScriptPage),
            ["emoji"]     = typeof(EmojiPage),
            ["file"]      = typeof(FilePage),
            ["video"]     = typeof(VideoPage),
            ["photo"]     = typeof(PhotoPage),
            ["translate"] = typeof(TranslatePage),
        };

        public void NavigateTo(Frame frame, string tagName)
        {
            var type = GetPageType(tagName)
                ?? typeof(ScriptPage);
            frame.Navigate(type);
        }

        public Type? GetPageType(string tagName)
        {
            _pageMap.TryGetValue(tagName, out var type);
            return type;
        }
    }
}
