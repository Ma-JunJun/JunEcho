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

using Win32Library.Window;

using Windows.ApplicationModel.DataTransfer;
using System.Threading.Tasks;

namespace JunEcho.Views.Pages
{
    public sealed partial class ScriptPage : Page
    {
        private static readonly Random _rng = new();
        private readonly ScriptPageVM ViewModel = App.Current.Services.GetService<ScriptPageVM>();
        private readonly IAdsorptionSettings adsorption = App.Current.Services.GetService<IAdsorptionSettings>();
        private readonly IWindowAdsorptionService windowAdsorption = App.Current.Services.GetService<IWindowAdsorptionService>();

        public ScriptPage()
        {
            InitializeComponent();
            this.DataContext = ViewModel;
            treeView.AddHandler(UIElement.TappedEvent, new TappedEventHandler(treeView_Tapped), true);
        }

        // ── Flyout Click handlers ──

        private async void NavEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectdItem == null) return;
            var text = await ShowDialog("Edit Script", ViewModel.SelectdItem.DisplayName ?? "");
            if (text != null)
                await ViewModel.EditScriptAsync(ViewModel.SelectdItem, text);
        }

        private async void NavAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog("Add Script", "");
            if (text != null)
                await ViewModel.AddScriptAsync(text);
        }

        private async void ChatEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectedChat == null) return;
            var text = await ShowDialog("Edit Chat", ViewModel.SelectedChat.CContent ?? "");
            if (text != null)
                await ViewModel.EditChatAsync(ViewModel.SelectedChat, text);
        }

        private async void ChatAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog("Add Chat", "");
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
            if (chat != ViewModel.SelectedChat) return;
            var leaf = FindRandomLeaf(chat);
            if (leaf != null) SendChatContent(leaf);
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
            var script = fe.DataContext as JunEcho.Model.Entities.Navigation.Impl.NavigationItem;
            while (script == null && fe != null)
            {
                var p = VisualTreeHelper.GetParent(fe) as FrameworkElement;
                script = p?.DataContext as JunEcho.Model.Entities.Navigation.Impl.NavigationItem; fe = p;
            }
            if (script == null) return;
            ViewModel.SelectdItem = script;
            ((MenuFlyout)Resources["NavContextFlyout"]).ShowAt(scriptNavigation, new FlyoutShowOptions { Position = e.GetPosition(scriptNavigation) });
        }

        private void SendChatContent(Chat chat)
        {
            if (adsorption.AdsorptionState)
            {
                var hwnd = windowAdsorption?.ActiveTarget?.CaretHwnd;
                if (hwnd != null) WindowHelper.SendText((nint)hwnd, chat.CContent, true);
            }
        }

        private static Chat? FindRandomLeaf(Chat chat)
        {
            if (chat.Children.Count == 0) return chat;
            var shuffled = chat.Children.OrderBy(_ => _rng.Next()).ToList();
            foreach (var child in shuffled)
            {
                var leaf = FindRandomLeaf(child);
                if (leaf != null) return leaf;
            }
            return null;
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
            e.AcceptedOperation = e.DataView.AvailableFormats.Contains(StandardDataFormats.Text)
                ? DataPackageOperation.Copy : DataPackageOperation.None;
        }

        private async void treeView_Drop(object sender, DragEventArgs e)
        {
            if (!e.DataView.AvailableFormats.Contains(StandardDataFormats.Text)) return;
            var text = e.DataView.GetTextAsync().GetResults();
            if (string.IsNullOrWhiteSpace(text)) return;
            var el = e.OriginalSource as DependencyObject; Chat? target = null;
            while (el != null)
            {
                if (el is TreeViewItem tvi) { target = tvi.DataContext as Chat; break; }
                el = VisualTreeHelper.GetParent(el);
            }
            await ViewModel.AddChatAsync(text, target);
        }
    }
}


