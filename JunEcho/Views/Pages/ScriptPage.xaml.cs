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
            this.DataContext = ViewModel;

            treeView.AddHandler(UIElement.TappedEvent, new TappedEventHandler(treeView_Tapped), true);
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
        }

        private void treeView_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe || fe.DataContext is not Chat chat)
                return;

            if (chat != ViewModel.SelectedChat)
                return;

            if ((chat.CContent?.Length ?? 0) < 6)
                return;

            SendChatContent(chat);
        }

        private void treeView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe) return;

            var chat = fe.DataContext as Chat;
            while (chat == null && fe != null)
            {
                var parent = VisualTreeHelper.GetParent(fe) as FrameworkElement;
                chat = parent?.DataContext as Chat;
                fe = parent;
            }
            if (chat == null) return;

            ViewModel.SelectedChat = chat;

            var flyout = (CommandBarFlyout)Resources["ChatContextFlyout"];
            flyout.ShowAt(treeView, new FlyoutShowOptions { Position = e.GetPosition(treeView) });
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
            if (e.DataView.AvailableFormats.Contains(StandardDataFormats.Text))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                return;
            }
            e.AcceptedOperation = DataPackageOperation.None;
        }

        private async void treeView_Drop(object sender, DragEventArgs e)
        {
            if (!e.DataView.AvailableFormats.Contains(StandardDataFormats.Text))
                return;

            var text = await e.DataView.GetTextAsync();
            if (string.IsNullOrWhiteSpace(text))
                return;

            // Walk up the visual tree to find the TreeViewItem that was dropped on
            var element = e.OriginalSource as DependencyObject;
            Chat? targetParent = null;
            while (element != null)
            {
                if (element is TreeViewItem tvi)
                {
                    targetParent = tvi.DataContext as Chat;
                    break;
                }
                element = VisualTreeHelper.GetParent(element);
            }

            await ViewModel.AddChatAsync(text, targetParent);
        }
    }
}
