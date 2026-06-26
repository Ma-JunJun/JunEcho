using CommonModel.Common.Enums;
using JunEcho.Services;
using JunEcho.Views.Pages;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// Maps tag-name strings / PageTag enums to page Types, consolidating
    /// navigation logic previously scattered across MainPage.xaml.cs switch statements.
    /// </summary>
    public sealed class NavigationService : INavigationService
    {
        private static readonly Dictionary<string, Type> _tagToPage = new()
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
            var type = GetPageType(tagName) ?? typeof(ScriptPage);
            frame.Navigate(type);
        }

        public void NavigateTo(Frame frame, PageTag pageTag)
        {
            NavigateTo(frame, pageTag.ToString().ToLowerInvariant());
        }

        public Type? GetPageType(string tagName)
        {
            _tagToPage.TryGetValue(tagName, out var type);
            return type;
        }
    }
}
