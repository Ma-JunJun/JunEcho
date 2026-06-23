using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;

namespace JunEcho.Views.Pages
{
    public sealed partial class EmojiPage : Page
    {
        private readonly EmojiPageVM ViewModel = App.Current.Services.GetService<EmojiPageVM>();

        public EmojiPage()
        {
            InitializeComponent();
        }
    }
}
