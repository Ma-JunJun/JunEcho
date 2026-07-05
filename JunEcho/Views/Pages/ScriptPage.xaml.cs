using JunEcho.Services;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

using SqlClient.Entity;

using System;
using System.Diagnostics;
using System.Linq;


using Windows.ApplicationModel.DataTransfer;
using System.Threading.Tasks;

namespace JunEcho.Views.Pages
{
    public sealed partial class ScriptPage : Page
    {
        public  ScriptPageVM ViewModel { get; set; } = App.Current.Services.GetService<ScriptPageVM>();

        public ScriptPage()
        {
            InitializeComponent();
            this.DataContext = ViewModel;
            treeView.AddHandler(UIElement.TappedEvent, new TappedEventHandler(treeView_Tapped), true);
            this.Unloaded += ScriptPage_Unloaded;
        }

        private void ScriptPage_Unloaded(object sender, RoutedEventArgs e)
        {
            this.Unloaded -= ScriptPage_Unloaded;
            scriptNavigation.RightTapped -= scriptNavigation_RightTapped;
            treeViewHost.DragOver-= treeView_DragOver;
            treeViewHost.Drop -= treeView_Drop;
            treeViewHost.RightTapped += treeView_RightTapped;
            treeView.DragOver -= treeView_DragOver;
            treeView.Drop -= treeView_Drop;
            treeView.SelectionChanged -= treeView_SelectionChanged;
            treeView.DragItemsCompleted -= treeView_DragItemsCompleted;
            treeView.RightTapped-= treeView_RightTapped;
            this.DataContext = null;
            treeView.ItemsSource = null;
            ViewModel.Titles.Clear();
            ViewModel.RootChats.Clear();
            this.Bindings.StopTracking();
            ViewModel = null;
        }

        // ── Flyout Click handlers ──

        private async void NavEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectdItem == null) return;
            var text = await ShowDialog("编辑组", ViewModel.SelectdItem.DisplayName ?? "");
            if (text != null)
                await ViewModel.EditScriptAsync(ViewModel.SelectdItem, text);
        }

        private async void NavAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog("添加组", "");
            if (text != null)
                await ViewModel.AddScriptAsync(text);
        }

        private async void ChatEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectedChat == null) return;
            var text = await ShowDialog("编辑话术", ViewModel.SelectedChat.CContent ?? "");
            if (text != null)
                await ViewModel.EditChatAsync(ViewModel.SelectedChat, text);
        }

        private async void ChatAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog("添加话术&组", "");
            if (text != null)
                await ViewModel.AddChatAsync(text);
        }

        private async Task<string?> ShowDialog(string title, string defaultText)
        {
            EditDialog.Title = title;
            EditTextBox.Text = defaultText;
            var result = await EditDialog.ShowAsync();
            return result == ContentDialogResult.Primary ? EditTextBox.Text : null;
        }

        // ── TreeView ──

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (args.AddedItems.FirstOrDefault() is not Chat chat) return;
            ViewModel.SelectedChat = chat;
        }

        private void treeView_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe || fe.DataContext is not Chat chat) return;
            ViewModel.OnChatTapped(chat);
        }

        private void treeViewHost_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            // Always show Chat flyout — Grid catches events even when TreeView is empty
            ((MenuFlyout)Resources["ChatContextFlyout"]).ShowAt(treeViewHost, new FlyoutShowOptions { Position = e.GetPosition(treeViewHost) });
        }

        private void treeView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe) return;
            var chat = fe.DataContext as Chat;
            while (chat == null && fe != null)
            {
                var p = VisualTreeHelper.GetParent(fe) as FrameworkElement;
                chat = p?.DataContext as Chat; fe = p;
            }
            if (chat == null) return;
            ViewModel.SelectedChat = chat;
            ((MenuFlyout)Resources["ChatContextFlyout"]).ShowAt(treeView, new FlyoutShowOptions { Position = e.GetPosition(treeView) });
        }

        private void scriptNavigation_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe) return;
            var script = fe.DataContext as CommonModel.Entities.Navigation.Impl.NavigationItem;
            while (script == null && fe != null)
            {
                var p = VisualTreeHelper.GetParent(fe) as FrameworkElement;
                script = p?.DataContext as CommonModel.Entities.Navigation.Impl.NavigationItem; fe = p;
            }
            if (script == null) return;
            ViewModel.SelectdItem = script;
            ((MenuFlyout)Resources["NavContextFlyout"]).ShowAt(scriptNavigation, new FlyoutShowOptions { Position = e.GetPosition(scriptNavigation) });
        }

        // ── Drag / Drop ──

        private async void treeView_DragItemsCompleted(TreeView sender, TreeViewDragItemsCompletedEventArgs args)
        {
            if (args.DropResult != DataPackageOperation.Move) return;
            foreach (var item in args.Items)
                if (item is Chat dragged) await ViewModel.OnNodeDroppedAsync(dragged);
        }

        private void treeView_DragOver(object sender, DragEventArgs e)
        {
            if (e.DataView.AvailableFormats.Contains(StandardDataFormats.Text))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                e.DragUIOverride.Caption = "Drop to add";
                e.DragUIOverride.IsCaptionVisible = true;
                e.DragUIOverride.IsContentVisible = false;
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
            }
        }
  

        private async void treeView_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (!e.DataView.AvailableFormats.Contains(StandardDataFormats.Text)) return;
            var deferral = e.GetDeferral();
            try
            {
                var text = await e.DataView.GetTextAsync();
                if (string.IsNullOrWhiteSpace(text)) return;
                await ViewModel.AddChatAsync(text, null);
            }
            finally
            {
                deferral.Complete();
            }
        }
    }
}






