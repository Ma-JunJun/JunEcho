using JunEcho.Services;
using JunEcho.Services.Impl;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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

            // Skip selection for items with short content, but allow expand
            if ((chat.CContent?.Length ?? 0) < 6)
            {
                var node = sender.ContainerFromItem(chat) as TreeViewNode;
                if (node != null)
                    sender.SelectedNodes.Remove(node);
                return;
            }

            ViewModel.SelectedChat = chat;
            //处理吸附后的逻辑
            if (adsorption.AdsorptionState)
            {
                var hwnd = windowAdsorption?.ActiveTarget?.CaretHwnd;
                if (hwnd != null)
                {
                    WindowHelper.SendText((nint)hwnd, chat.CContent,true);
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
