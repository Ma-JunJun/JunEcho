using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SqlClient.Entity;

using System.Diagnostics;
using System.Linq;
using Windows.ApplicationModel.DataTransfer;

namespace JunEcho.Views.Pages
{
    public sealed partial class ScriptPage : Page
    {
        private readonly ScriptPageVM _ = App.Current.Services.GetServices<ScriptPageVM>().Last();

        public ScriptPage()
        {
            InitializeComponent();
        }

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (args.AddedItems.FirstOrDefault() is not Chat chat)
                return;

            // 内容少于 6 个字符，禁止选中/聚焦，但允许展开子节点
            if ((chat.CContent?.Length ?? 0) < 6)
            {
                var node = sender.ContainerFromItem(chat) as TreeViewNode;
                if (node != null)
                    sender.SelectedNodes.Remove(node);
                return;
            }

            _.SelectedChat = chat;
        }

        private async void treeView_DragItemsCompleted(TreeView sender, TreeViewDragItemsCompletedEventArgs args)
        {
            if (args.DropResult != DataPackageOperation.Move)
                return;

            foreach (var item in args.Items)
            {
                if (item is Chat dragged)
                    await _.OnNodeDroppedAsync(dragged);
            }
        }

        private void treeView_DragOver(object sender, DragEventArgs e)
        {
            if(e.DataView.Contains(StandardDataFormats.Text))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                return;
            }
            e.AcceptedOperation = DataPackageOperation.None;
        }

        private async void treeView_Drop(object sender, DragEventArgs e)
        {
            Debug.WriteLine($"逻辑处理完毕了:{e.OriginalSource}");
        }
    }
}
