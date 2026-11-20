using CommonModel.Common.Enums;
using CommonModel.Entities;
using CommonModel.Theming;

using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace JunEcho.Views.Pages
{
    public sealed partial class EmojiPage : Page
    {
        private static readonly string EmojiRegionKey = ThemeKeys.Page(PageTag.EMOJI);

        private static IThemeService Theme => App.Current.Services.GetService<IThemeService>()!;

        private static INotificationService Notification => App.Current.Services.GetRequiredService<INotificationService>();

        /// <summary>页面内就地提示的自动收起计时（与警告类 5 秒一致）。</summary>
        private readonly DispatcherTimer _adsorptionWarningTimer = new() { Interval = TimeSpan.FromSeconds(5) };

        /// <summary>操作结果走全局通知，同一操作反复触发时按 DedupeKey 合并。</summary>
        private static void NotifyResult(string title, string message, string dedupeKey)
        {
            Notification.Show(new NoticeRequest(
                NoticeLevel.Success,
                message,
                title,
                DedupeKey: dedupeKey,
                Scope: EmojiRegionKey));
        }

        public  EmojiPageVM ViewModel { get; set; } = App.Current.Services.GetService<EmojiPageVM>();
        

        public EmojiPage()
        {
            InitializeComponent();
            this.DataContext = ViewModel;
            this.Loaded += EmojiPage_Loaded;
            this.Unloaded += EmojiPage_Unloaded;

            _adsorptionWarningTimer.Tick += AdsorptionWarningTimer_Tick;
            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
            ViewModel.AdsorptionWarningRaised += ViewModel_AdsorptionWarningRaised;
        }

        /// <summary>连续触发时重置计时，始终只有一个计时器在跑。</summary>
        private void ViewModel_AdsorptionWarningRaised(object? sender, EventArgs e)
        {
            _adsorptionWarningTimer.Stop();
            _adsorptionWarningTimer.Start();
        }

        /// <summary>提示被关闭（含用户手动关闭）后停止计时。</summary>
        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(EmojiPageVM.IsAdsorptionWarningOpen) && ViewModel?.IsAdsorptionWarningOpen != true)
            {
                _adsorptionWarningTimer.Stop();
            }
        }

        private void AdsorptionWarningTimer_Tick(object? sender, object e)
        {
            _adsorptionWarningTimer.Stop();

            if (ViewModel != null)
            {
                ViewModel.IsAdsorptionWarningOpen = false;
            }
        }

        private async void EmojiPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                await ViewModel.LoadAsync();
            }
        }

        /// <summary>数据模板内元素按当前主题落值（覆盖虚拟化后新建的元素）。</summary>
        private void ThemedText_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element)
            {
                ThemeVisualTree.ApplyTo(element, Theme, EmojiRegionKey);
            }
        }

        private void EmojiPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _adsorptionWarningTimer.Stop();

            if (ViewModel == null) return;

            ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            ViewModel.AdsorptionWarningRaised -= ViewModel_AdsorptionWarningRaised;

            DataContext = null;
            foreach (var group in ViewModel.ItemGroups)
            {
                foreach (var item in group.Children)
                {
                    item.Source = null;
                }
                group.Children.Clear();
            }
            ViewModel.ItemGroups.Clear();
            ViewModel.GroupedView.Source = null;
            ViewModel = null;
            this.Loaded -= EmojiPage_Loaded;
            this.Unloaded -= EmojiPage_Unloaded;
        }

        private void ZoomView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            ((MenuFlyout)Resources["GroupFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
            ThemeScope.GetHost(this)?.ApplyPopupsDeferred();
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

            var result = await EditDialog.ShowThemedAsync(ThemeScope.GetHost(this));
            if (result == ContentDialogResult.Primary)
            {
                var groupName = EditTextBoxGroup.Text?.Trim();
                var tags = EditTextBoxTags.Text?.Trim();

                if (string.IsNullOrEmpty(groupName))
                    return;

                await ViewModel.AddGroupAsync(groupName, tags);

                NotifyResult("新建组", $"已创建新组：{groupName}", "emoji.group.create");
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

            var result = await EditDialog.ShowThemedAsync(ThemeScope.GetHost(this));
            if (result == ContentDialogResult.Primary)
            {
                var groupName = EditTextBoxGroup.Text?.Trim();
                var tags = EditTextBoxTags.Text?.Trim();

                if (string.IsNullOrEmpty(groupName))
                    return;

                await ViewModel.UpdateGroupAsync(groupId, groupName, tags);

                NotifyResult("修改组", $"已修改组：{groupName}", "emoji.group.update");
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

            if (!await ConfirmDeleteAsync("删除组", $"将删除组“{groupName}”及其中的 {childCount} 个表情，并同时删除本机原图与缩略图缓存。删除后无法恢复。"))
                return;

            await ViewModel.DeleteGroupAsync(groupId);

            NotifyResult("删除组", $"已删除组：{groupName}，包含 {childCount} 个表情", "emoji.group.delete");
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

            var result = await EditDialog.ShowThemedAsync(ThemeScope.GetHost(this));
            if (result == ContentDialogResult.Primary)
            {
                var tags = EditTextBoxTags.Text?.Trim();
                await ViewModel.UpdateItemTagsAsync(item.Id, tags);

                NotifyResult("更新标签", "已更新标签", "emoji.item.tags");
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

            if (!await ConfirmDeleteAsync("删除表情", "将删除该表情，并同时删除本机原图与缩略图缓存。删除后无法恢复。"))
                return;

            await ViewModel.DeleteItemAsync(item.Id);

            NotifyResult("删除表情", "已删除表情", "emoji.item.delete");
        }

        /// <summary>删除前的二次确认；仅主按钮返回 true。</summary>
        private async Task<bool> ConfirmDeleteAsync(string title, string message)
        {
            ConfirmDialog.Title = title;
            ConfirmDialog.Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap };
            var result = await ConfirmDialog.ShowThemedAsync(ThemeScope.GetHost(this));
            return result == ContentDialogResult.Primary;
        }


        private void ZoomViewItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            ((MenuFlyout)Resources["GroupItemFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
            ThemeScope.GetHost(this)?.ApplyPopupsDeferred();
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
                e.Data.Properties.Add(ViewModel.DragDataKey, draggedItem.Id);
                e.Data.SetText(draggedItem.Id); // 兼容默认拖放
                e.Data.RequestedOperation = DataPackageOperation.Move | DataPackageOperation.Copy;

                // 封装文件路径（用于外部拖动，如拖到Explorer）
                if (!string.IsNullOrEmpty(draggedItem.Source) && System.IO.File.Exists(draggedItem.Source))
                {
                    var file = await StorageFile.GetFileFromPathAsync(draggedItem.Source);
                    e.Data.SetStorageItems([file]);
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
                ViewModel.PendingImportFiles = items;
            }
            finally
            {
                deferral.Complete();
            }
        }
    }
}
