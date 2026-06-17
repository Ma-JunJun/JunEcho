using JunEcho.Model.Entities.Navigation.Impl;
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
#pragma warning disable CS4014
            _.InitializeAsync(DispatcherQueue);
#pragma warning restore CS4014
        }

        private void ScriptNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            _.SelectdItem = (NavigationItem)args.SelectedItem;
        }

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (args.AddedItems.FirstOrDefault() is Chat chat)
                _.SelectedChat = chat;
        }
    }
}
