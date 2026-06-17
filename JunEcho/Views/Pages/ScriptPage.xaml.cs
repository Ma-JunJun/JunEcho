using JunEcho.ViewModel.Pages;
using Microsoft.UI.Xaml.Controls;
using SqlClient.Entity;
using System.Linq;

namespace JunEcho.Views.Pages
{
    public sealed partial class ScriptPage : Page
    {
        private readonly ScriptPageVM _ = new();

        public ScriptPage()
        {
            InitializeComponent();
        }

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (args.AddedItems.FirstOrDefault() is Chat chat)
                _.SelectedChat = chat;
        }
    }
}
