using JunEcho.Services;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using SqlClient.Entity;

using System.Diagnostics;
using System.Linq;

using Win32Library.Window;

using Windows.ApplicationModel.DataTransfer;

namespace JunEcho.Views.Pages
{
    public sealed partial class ScriptPage : Page
    {
        private readonly ScriptPageVM ViewModel = App.Current.Services.GetService<ScriptPageVM>();
        private readonly IAdsorptionSettings adsorption = App.Current.Services.GetService<IAdsorptionSettings>();
        private readonly IWindowAdsorptionService windowAdsorption = App.Current.Services.GetService<IWindowAdsorptionService>();

        public ScriptPage()
        {
            InitializeComponent();
        }

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (args.AddedItems.FirstOrDefault() is not Chat chat)
                return;

            if ((chat.CContent?.Length ?? 0) < 6)
            {
                var node = sender.ContainerFromItem(chat) as TreeViewNode;
                if (node != null)
                    sender.SelectedNodes.Remove(node);
                return;
            }

            ViewModel.SelectedChat = chat;
            SendChatContent(chat);
        }

        /// <summary>
        /// Re-trigger send on re-tap of an already-selected item.
        /// SelectionChanged only fires on new selections.
        /// </summary>
        private void treeView_Tapped(object sender, TappedRoutedEventArgs e)
        {
            // Walk up the visual tree to find the tapped TreeViewItem
            var element = e.OriginalSource as DependencyObject;
            while (element != null && element is not TreeViewItem)
                element = VisualTreeHelper.GetParent(element);

            if (element is not TreeViewItem tvi || tvi.DataContext is not Chat chat)
                return;

            // Only re-trigger if this item is already selected
            var node = treeView.ContainerFromItem(chat) as TreeViewNode;
            if (node == null || !treeView.SelectedNodes.Contains(node))
                return;

            SendChatContent(chat);
        }

        private void SendChatContent(Chat chat)
        {
            if (adsorption.AdsorptionState)
            {
                var hwnd = windowAdsorption?.ActiveTarget?.CaretHwnd;
                if (hwnd != null)
                {
                    WindowHelper.SendText((nint)hwnd, chat.CContent, true);
                }
            }
        }

        private async void treeView_DragItemsCompleted(TreeView sender, TreeViewDragItemsCompletedEventArgs args)
        {
            if (args.DropResult != DataPackageOperation.Move)
                return;

            foreach (var item in args.Items)
            {
                if (item is Chat dragged)
                    await ViewModel.OnNodeDroppedAsync(dragged);
            }
        }

        private void treeView_DragOver(object sender, DragEventArgs e)
        {
            if (e.DataView.Contains(StandardDataFormats.Text))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                return;
            }
            e.AcceptedOperation = DataPackageOperation.None;
        }

        private async void treeView_Drop(object sender, DragEventArgs e)
        {
            Debug.WriteLine($"Drop handled: {e.OriginalSource}");
        }
    }
}

