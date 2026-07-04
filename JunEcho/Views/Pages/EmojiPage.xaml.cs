using CommonModel.Entities;

using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace JunEcho.Views.Pages
{
    public sealed partial class EmojiPage : Page
    {
        private readonly EmojiPageVM ViewModel = App.Current.Services.GetService<EmojiPageVM>();
        // 拖动数据的key，用于区分来自ZoomedInView还是Explorer
        private const string DragDataKey = "EmojiItem_FromZoomedInView";

        public EmojiPage()
        {
            InitializeComponent();
            this.DataContext = ViewModel;
            this.Loaded += EmojiPage_Loaded;
            this.Unloaded += EmojiPage_Unloaded;
        }

        private async void EmojiPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                await ViewModel.LoadAsync();
            }
        }

        private void EmojiPage_Unloaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel == null) return;
            DataContext = null;
            foreach (var group in ViewModel.ItemGroups)
            {
                foreach (var item in group.Children)
                {
                    item.Source = null;
                    item.Order = null;
                    item.Id = String.Empty;
                    item.Type = null;
                    item.Tags = null;
                    item.PId = null;
                }
                group.Children.Clear();
                group.Order = null;
                group.Id = String.Empty;
                group.Tags = null;
                group.Type = null;
            }
            ViewModel.ItemGroups.Clear();
            ViewModel.GroupedView.Source = null;
            this.Loaded -= EmojiPage_Loaded;
            this.Unloaded -= EmojiPage_Unloaded;
            GC.Collect();
        }

        private void ZoomView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            ((MenuFlyout)Resources["GroupFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
            var txtbox = e.OriginalSource as TextBlock;
            if (txtbox != null)
            {
                ViewModel.RightGroupItemData.Id = (string)txtbox.Tag;
            }
            else
            {
                ViewModel.RightGroupItemData.Id = String.Empty;
            }
        }

        /// <summary>
        /// 新建组：显示编辑对话框
        /// </summary>
        private async void AddGroup_Click(object sender, RoutedEventArgs e)
        {
            EditDialog.Title = "新建组";
            EditTextBoxGroup.Text = string.Empty;
            EditTextBoxTags.Text = string.Empty;

            var result = await EditDialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                var groupName = EditTextBoxGroup.Text?.Trim();
                var tags = EditTextBoxTags.Text?.Trim();

                if (string.IsNullOrEmpty(groupName))
                    return;

                await ViewModel.AddGroupAsync(groupName, tags);

                MessageBar.Title = "操作成功";
                MessageBar.Message = $"已创建新组：{groupName}";
                MessageBar.Severity = InfoBarSeverity.Success;
                MessageBar.IsOpen = true;
            }
        }

        /// <summary>
        /// 修改组：显示编辑对话框
        /// </summary>
        private async void EditGroup_Click(object sender, RoutedEventArgs e)
        {
            var groupId = ViewModel.RightGroupItemData.Id;
            if (string.IsNullOrEmpty(groupId))
                return;

            var group = ViewModel.ItemGroups.FirstOrDefault(g => g.Id == groupId);
            if (group == null)
                return;

            EditDialog.Title = "修改组";
            EditTextBoxGroup.Text = group.Group ?? string.Empty;
            EditTextBoxTags.Text = group.Tags ?? string.Empty;

            var result = await EditDialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                var groupName = EditTextBoxGroup.Text?.Trim();
                var tags = EditTextBoxTags.Text?.Trim();

                if (string.IsNullOrEmpty(groupName))
                    return;

                await ViewModel.UpdateGroupAsync(groupId, groupName, tags);

                MessageBar.Title = "操作成功";
                MessageBar.Message = $"已修改组：{groupName}";
                MessageBar.Severity = InfoBarSeverity.Success;
                MessageBar.IsOpen = true;
            }
        }

        /// <summary>
        /// 删除组：递归删除子项和文件
        /// </summary>
        private async void DeleteGroup_Click(object sender, RoutedEventArgs e)
        {
            var groupId = ViewModel.RightGroupItemData.Id;
            if (string.IsNullOrEmpty(groupId))
                return;

            var group = ViewModel.ItemGroups.FirstOrDefault(g => g.Id == groupId);
            if (group == null)
                return;

            var groupName = group.Group ?? "未知组";
            var childCount = group.Children.Count;

            await ViewModel.DeleteGroupAsync(groupId);

            MessageBar.Title = "操作成功";
            MessageBar.Message = $"已删除组：{groupName}，包含 {childCount} 个表情";
            MessageBar.Severity = InfoBarSeverity.Success;
            MessageBar.IsOpen = true;
        }

        /// <summary>
        /// 编辑标签：显示编辑对话框
        /// </summary>
        private async void EditItemTags_Click(object sender, RoutedEventArgs e)
        {
            var item = ViewModel.RightGroupChildItemData;
            if (item == null || string.IsNullOrEmpty(item.Id))
                return;

            // 获取所属组名
            var group = ViewModel.ItemGroups.FirstOrDefault(g => g.Children.Any(c => c.Id == item.Id));
            var groupName = group?.Group ?? "未知组";

            EditDialog.Title = "编辑标签";
            EditTextBoxGroup.Text = groupName;
            EditTextBoxGroup.IsEnabled = false; // 组名只读
            EditTextBoxTags.Text = item.Tags ?? string.Empty;

            var result = await EditDialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                var tags = EditTextBoxTags.Text?.Trim();
                await ViewModel.UpdateItemTagsAsync(item.Id, tags);

                MessageBar.Title = "操作成功";
                MessageBar.Message = "已更新标签";
                MessageBar.Severity = InfoBarSeverity.Success;
                MessageBar.IsOpen = true;
            }

            EditTextBoxGroup.IsEnabled = true;
        }

        /// <summary>
        /// 删除表情项：删除文件和记录
        /// </summary>
        private async void DeleteItem_Click(object sender, RoutedEventArgs e)
        {
            var item = ViewModel.RightGroupChildItemData;
            if (item == null || string.IsNullOrEmpty(item.Id))
                return;

            await ViewModel.DeleteItemAsync(item.Id);

            MessageBar.Title = "操作成功";
            MessageBar.Message = "已删除表情";
            MessageBar.Severity = InfoBarSeverity.Success;
            MessageBar.IsOpen = true;
        }

        private void ZoomViewItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            ((MenuFlyout)Resources["GroupItemFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
            var img = e.OriginalSource as Image;
            if (img != null)
            {
                var item = img.DataContext as EmojiItem;
                if (item != null)
                {
                    ViewModel.RightGroupChildItemData = item;
                }
            }
            else
            {
                ViewModel.RightGroupChildItemData = new();
            }
            e.Handled = true;
        }

        // ========== ZoomedInView 内部拖动逻辑 ==========

        /// <summary>
        /// 拖动开始：封装EmojiItem的ID + key标识 + 文件路径（支持外部拖放）
        /// </summary>
        private async void EmojiListView_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
        {
            if (e.Items.Count > 0 && e.Items[0] is EmojiItem draggedItem)
            {
                // 封装数据：key + item ID（用于内部拖动）
                e.Data.Properties.Add(DragDataKey, draggedItem.Id);
                e.Data.SetText(draggedItem.Id); // 兼容默认拖放
                e.Data.RequestedOperation = DataPackageOperation.Move | DataPackageOperation.Copy;

                // 封装文件路径（用于外部拖动，如拖到Explorer）
                if (!string.IsNullOrEmpty(draggedItem.Source) && System.IO.File.Exists(draggedItem.Source))
                {
                    var file = await StorageFile.GetFileFromPathAsync(draggedItem.Source);
                    e.Data.SetStorageItems(new List<IStorageItem> { file });
                }

                // 切换到ZoomedOutView
                zoomView.IsZoomedInViewActive = false;
            }
        }

        /// <summary>
        /// 拖动完成：切换回ZoomedInView，刷新数据
        /// </summary>
        private async void EmojiListView_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
        {
            zoomView.IsZoomedInViewActive = true;

            if (args.DropResult == DataPackageOperation.Move)
            {
                await ViewModel.LoadAsync();
            }
        }

        // ========== ZoomedInView 外部拖动逻辑 ==========

        // 记录待导入的外部文件
        private IReadOnlyList<Windows.Storage.IStorageItem> _pendingImportFiles;

        /// <summary>
        /// 外部文件拖入：切换到组视图，让用户选择目标组
        /// </summary>
        private void EmojiListView_DragOver(object sender, DragEventArgs e)
        {
            // 没有组时不接受拖动
            if (ViewModel.ItemGroups.Count == 0)
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            // 检查是否包含文件
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                e.DragUIOverride.Caption = "选择要导入到的组";
                e.DragUIOverride.IsCaptionVisible = true;

                // 切换到ZoomedOutView，让用户选择目标组
                if (zoomView.IsZoomedInViewActive)
                {
                    zoomView.IsZoomedInViewActive = false;
                }
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
            }
        }

        /// <summary>
        /// 外部文件放置：记录文件，等待用户在组视图中选择目标组
        /// </summary>
        private async void EmojiListView_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;

            if (!e.DataView.Contains(StandardDataFormats.StorageItems))
                return;

            var deferral = e.GetDeferral();
            try
            {
                var items = await e.DataView.GetStorageItemsAsync();
                if (items.Count == 0)
                    return;

                // 记录待导入的文件
                _pendingImportFiles = items;
            }
            finally
            {
                deferral.Complete();
            }
        }

        // ========== ZoomedOutView 拖放逻辑 ==========

        /// <summary>
        /// 组标题DragOver：接受内部拖动或外部文件拖入
        /// </summary>
        private void ZoomedOutItem_DragOver(object sender, DragEventArgs e)
        {
            // 检查是否来自ZoomedInView（内部拖动）
            bool isFromZoomedInView = e.DataView.Properties.ContainsKey(DragDataKey);
            // 检查是否包含外部文件
            bool hasStorageItems = e.DataView.Contains(StandardDataFormats.StorageItems);

            if (isFromZoomedInView || hasStorageItems)
            {
                e.AcceptedOperation = isFromZoomedInView ? DataPackageOperation.Move : DataPackageOperation.Copy;
                e.DragUIOverride.Caption = isFromZoomedInView ? "移动到此组" : "导入到此组";
                e.DragUIOverride.IsCaptionVisible = true;
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
            }
        }

        /// <summary>
        /// 组标题Drop：处理内部拖动或外部文件导入
        /// </summary>
        private async void ZoomedOutItem_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;

            var deferral = e.GetDeferral();
            try
            {
                // 从DataContext获取目标组
                EmojiItemGroup targetGroup = null;
                if (sender is TextBlock textBlock &&
                    textBlock.DataContext is Microsoft.UI.Xaml.Data.ICollectionViewGroup collectionGroup &&
                    collectionGroup.Group is EmojiItemGroup group)
                {
                    targetGroup = group;
                }

                if (targetGroup == null)
                    return;

                // 处理内部拖动（来自ZoomedInView）
                bool isInternalDrag = e.DataView.Properties.ContainsKey(DragDataKey);
                bool hasStorageItems = e.DataView.Contains(StandardDataFormats.StorageItems);
                bool hasPendingFiles = _pendingImportFiles != null && _pendingImportFiles.Count > 0;

                if (isInternalDrag)
                {
                    var itemId = e.DataView.Properties[DragDataKey] as string;
                    if (string.IsNullOrEmpty(itemId))
                        return;

                    var draggedItem = ViewModel.FindEmojiItemById(itemId);
                    if (draggedItem == null)
                        return;

                    await ViewModel.MoveItemToGroupAsync(draggedItem, targetGroup.Id);
                }
                // 处理外部文件导入
                else if (hasStorageItems)
                {
                    var items = await e.DataView.GetStorageItemsAsync();
                    if (items.Count > 0)
                    {
                        await ViewModel.ImportFilesAsync(items, targetGroup.Id);
                    }
                }
                else if (hasPendingFiles)
                {
                    await ViewModel.ImportFilesAsync(_pendingImportFiles, targetGroup.Id);
                    _pendingImportFiles = null;
                }
            }
            finally
            {
                deferral.Complete();
            }
        }
    }
}
