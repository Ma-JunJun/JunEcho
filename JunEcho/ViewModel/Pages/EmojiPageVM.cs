using CommunityToolkit.Mvvm.ComponentModel;

using CommonModel.Entities;

using JunEcho.Services;

using Microsoft.UI.Xaml.Data;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.Input;
using CommonModel.Utility;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Microsoft.UI.Xaml.Controls;
using Win32Library.Window;
using Win32Library.Common.Core;
using Microsoft.UI.Dispatching;
using System.Threading;
using CommonModel.Common;

namespace JunEcho.ViewModel.Pages
{
    public partial class EmojiPageVM : ObservableObject
    {
        private readonly IEmojiService _emojiService;
        private readonly IWindowAdsorptionService _adsorptionService;
        private readonly IAdsorptionSettings _adsorptionSettings;
        private readonly DispatcherQueue _dispatcherQueue;

        // 拖动数据的key，用于区分来自ZoomedInView还是Explorer
        public  string DragDataKey  = "EmojiItem_FromZoomedInView";

        [ObservableProperty]
        private ObservableCollection<EmojiItemGroup> _itemGroups = [];

        [ObservableProperty]
        private EmojiItemGroup rightGroupItemData = new();

        [ObservableProperty]
        private EmojiItem rightGroupChildItemData = new();

        [ObservableProperty]
        private string messageTitle = string.Empty;

        [ObservableProperty]
        private string messageContent = string.Empty;

        [ObservableProperty]
        private bool isMessageOpen;

        [ObservableProperty]
        private InfoBarSeverity messageSeverity = InfoBarSeverity.Success;


        // 记录待导入的外部文件
        [ObservableProperty]
        private IReadOnlyList<IStorageItem> _pendingImportFiles ;

        /// <summary>
        /// Grouped view for SemanticZoom. Source is set to ItemGroups so the
        /// GridView sees one group per EmojiItemGroup, with Children as items.
        /// </summary>

        [ObservableProperty]
        private CollectionViewSource groupedView;

        public EmojiPageVM(IEmojiService? emojiService, IWindowAdsorptionService? adsorptionService, IAdsorptionSettings? adsorptionSettings, DispatcherQueue? dispatcherQueue)
        {
            _emojiService = emojiService is null ? throw new ArgumentNullException(nameof(emojiService)) : emojiService;
            _adsorptionService = adsorptionService ?? throw new ArgumentNullException(nameof(adsorptionService));
            _adsorptionSettings = adsorptionSettings ?? throw new ArgumentNullException(nameof(adsorptionSettings));
            _dispatcherQueue = dispatcherQueue ?? throw new ArgumentNullException(nameof(dispatcherQueue));

            GroupedView = new CollectionViewSource
            {
                IsSourceGrouped = true,
                ItemsPath = new PropertyPath(nameof(EmojiItemGroup.Children)),
                Source = _itemGroups
            };
        }

        /// <summary>
        /// 显示消息提示
        /// </summary>
        public void ShowMessage(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Success)
        {
            MessageTitle = title;
            MessageContent = message;
            MessageSeverity = severity;
            IsMessageOpen = true;
        }

        /// <summary>
        /// 从数据库异步加载 Emoji 分组数据，页面 Loaded 事件触发。
        /// </summary>
        public async Task LoadAsync()
        {
            var groups = await _emojiService.LoadGroupsAsync();

            // 重新连接 Source（Unloaded 时可能被置空）
            if (GroupedView.Source != ItemGroups)
            {
                GroupedView.Source = ItemGroups;
            }

            ItemGroups.Clear();
            foreach (var g in groups)
            {
                ItemGroups.Add(g);
            }
        }

        /// <summary>
        /// 发送表情：复制文件到剪贴板，然后粘贴到目标窗口
        /// </summary>
        public async Task SendMessageAsync(EmojiItem item)
        {
            if (item == null)
                return;

            // 检查吸附状态
            if (!_adsorptionSettings.AdsorptionState)
            {
                ShowMessage("发送失败", "请先开启吸附功能", InfoBarSeverity.Warning);
                return;
            }

            if (string.IsNullOrEmpty(item.Source))
                return;

            // 检查本地文件是否存在
            if (!File.Exists(item.Source))
            {
                ShowMessage("发送失败", "文件不存在", InfoBarSeverity.Error);
                return;
            }

            var file = await StorageFile.GetFileFromPathAsync(item.Source);

            // 备份原始剪贴板内容
            var backupContent = Clipboard.GetContent();
            var backupText = backupContent.Contains(StandardDataFormats.Text)
                ? await backupContent.GetTextAsync()
                : null;

            try
            {
                // 设置文件到剪贴板
                var dataPackage = new DataPackage();
                dataPackage.SetStorageItems([file]);
                Clipboard.SetContent(dataPackage);

                // 模拟Ctrl+V粘贴到目标窗口
                // TODO: 需要调用Win32 API模拟键盘输入
                if (_adsorptionService.ActiveTarget.CaretHwnd != IntPtr.Zero)
                {
                    WindowHelper.SendKey(_adsorptionService.ActiveTarget.CaretHwnd, VK.V, ModifierKey.Ctrl);
                    WindowHelper.SendKey(_adsorptionService.ActiveTarget.CaretHwnd, VK.RETURN, ModifierKey.None);
                }

                ShowMessage("发送成功", "表情已发送");
            }
            catch (Exception ex)
            {
                ShowMessage("发送失败", ex.Message, InfoBarSeverity.Error);
            }
            finally
            {
                // 延迟后恢复原始剪贴板
                await Task.Delay(100);
                Clipboard.Clear();
                if (backupText != null)
                {
                    var restorePackage = new DataPackage();
                    restorePackage.SetText(backupText);
                    Clipboard.SetContent(restorePackage);
                }
            }
        }

        /// <summary>
        /// 根据ID查找EmojiItem
        /// </summary>
        public EmojiItem FindEmojiItemById(string itemId)
        {
            foreach (var group in ItemGroups)
            {
                var item = group.Children.FirstOrDefault(c => c.Id == itemId);
                if (item != null)
                    return item;
            }
            return null;
        }

        /// <summary>
        /// 新建分组
        /// </summary>
        public async Task AddGroupAsync(string groupName, string tags)
        {
            if (string.IsNullOrEmpty(groupName))
                return;

            // 生成不重复的Order值
            int order = ItemGroups.Count > 0
                ? ItemGroups.Max(g => g.Order ?? 0) + 1
                : 0;

            var newGroup = new EmojiItemGroup
            {
                Id = Guid.NewGuid().ToString(),
                Group = groupName,
                Type = "Emoji",
                Order = order,
                Tags = tags
            };

            // 添加到内存集合
            ItemGroups.Add(newGroup);

            // 保存到数据库
            await _emojiService.InsertGroupAsync(newGroup);
        }

        /// <summary>
        /// 修改分组
        /// </summary>
        public async Task UpdateGroupAsync(string groupId, string groupName, string tags)
        {
            if (string.IsNullOrEmpty(groupId) || string.IsNullOrEmpty(groupName))
                return;

            var group = ItemGroups.FirstOrDefault(g => g.Id == groupId);
            if (group == null)
                return;

            // 更新内存中的数据
            group.Group = groupName;
            group.Tags = tags;

            // 更新数据库
            await _emojiService.UpdateGroupAsync(group);
        }

        /// <summary>
        /// 删除分组（递归删除子项+删除文件）
        /// </summary>
        public async Task DeleteGroupAsync(string groupId)
        {
            if (string.IsNullOrEmpty(groupId))
                return;

            var group = ItemGroups.FirstOrDefault(g => g.Id == groupId);
            if (group == null)
                return;

            // 删除子项的文件
            foreach (var child in group.Children)
            {
                if (!string.IsNullOrEmpty(child.Source) && System.IO.File.Exists(child.Source))
                {
                    try
                    {
                        System.IO.File.Delete(child.Source);
                    }
                    catch
                    {
                        // 文件删除失败，忽略
                    }
                }
            }

            // 从内存中移除
            ItemGroups.Remove(group);

            // 从数据库中删除（先删子项，再删组）
            await _emojiService.DeleteGroupAsync(groupId);
        }

        /// <summary>
        /// 更新表情项标签
        /// </summary>
        public async Task UpdateItemTagsAsync(string itemId, string tags)
        {
            if (string.IsNullOrEmpty(itemId))
                return;

            var item = FindEmojiItemById(itemId);
            if (item == null)
                return;

            // 更新内存
            item.Tags = tags;

            // 更新数据库
            await _emojiService.UpdateItemTagsAsync(itemId, tags);
        }

        /// <summary>
        /// 删除表情项（删除文件+删除记录）
        /// </summary>
        public async Task DeleteItemAsync(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return;

            var item = FindEmojiItemById(itemId);
            if (item == null)
                return;

            // 删除文件
            if (!string.IsNullOrEmpty(item.Source) && System.IO.File.Exists(item.Source))
            {
                try
                {
                    System.IO.File.Delete(item.Source);
                }
                catch
                {
                    // 文件删除失败，忽略
                }
            }

            // 从内存中移除
            foreach (var group in ItemGroups)
            {
                if (group.Children.Contains(item))
                {
                    group.Children.Remove(item);
                    break;
                }
            }

            // 从数据库中删除
            await _emojiService.DeleteItemAsync(itemId);
        }

        /// <summary>
        /// 将EmojiItem移动到目标组
        /// </summary>
        public async Task MoveItemToGroupAsync(EmojiItem draggedItem, string targetGroupId)
        {
            if (draggedItem == null || string.IsNullOrEmpty(targetGroupId))
                return;

            // 找到源组和目标组
            var sourceGroup = ItemGroups.FirstOrDefault(g => g.Children.Any(c => c.Id == draggedItem.Id));
            var targetGroup = ItemGroups.FirstOrDefault(g => g.Id == targetGroupId);

            if (sourceGroup == null || targetGroup == null)
                return;

            // 同组不需要移动
            if (sourceGroup.Id == targetGroupId)
                return;

            // 从源组移除
            sourceGroup.Children.Remove(draggedItem);

            // 更新父级ID
            draggedItem.PId = targetGroupId;

            // 添加到目标组
            targetGroup.Children.Add(draggedItem);

            // 更新数据库
            await _emojiService.UpdateItemParentAsync(draggedItem.Id, targetGroupId);

            // 更新排序
            for (int i = 0; i < targetGroup.Children.Count; i++)
            {
                targetGroup.Children[i].Order = i;
                await _emojiService.UpdateItemOrderAsync(targetGroup.Children[i].Id, i);
            }

            for (int i = 0; i < sourceGroup.Children.Count; i++)
            {
                sourceGroup.Children[i].Order = i;
                await _emojiService.UpdateItemOrderAsync(sourceGroup.Children[i].Id, i);
            }
        }

        /// <summary>
        /// 导入外部文件到指定组
        /// </summary>
        public async Task ImportFilesAsync(IReadOnlyList<IStorageItem> files, string targetGroupId)
        {
            if (files == null || files.Count == 0 || string.IsNullOrEmpty(targetGroupId))
                return;

            var targetGroup = ItemGroups.FirstOrDefault(g => g.Id == targetGroupId);
            if (targetGroup == null)
                return;

            // 获取支持的图片格式
            var supportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp"
            };

            // 确保Emoji目录存在
            CommonModel.Common.AppDataPaths.EnsureDirectories();

            int order = targetGroup.Children.Count;

            foreach (var file in files)
            {
                if (file is StorageFile storageFile)
                {
                    // 检查文件扩展名
                    var ext = Path.GetExtension(storageFile.Name);
                    if (!supportedExtensions.Contains(ext))
                        continue;

                    string destPath;

                    // 使用Stream读取文件，不依赖文件路径
                    using var stream = await storageFile.OpenStreamForReadAsync();

                    // webp格式需要转换（静态->png，动画->gif）
                    if (ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
                    {
                        destPath = await stream.ConvertWebpFromStreamAsync(CommonModel.Common.AppDataPaths.Emoji);
                    }
                    else
                    {
                        // 复制文件到AppDataPaths.Emoji目录
                        var destFileName = $"{Guid.NewGuid()}{ext}";
                        destPath = System.IO.Path.Combine(CommonModel.Common.AppDataPaths.Emoji, destFileName);
                        
                        using var destStream = File.Create(destPath);
                        await stream.CopyToAsync(destStream);
                    }

                    // 创建EmojiItem
                    var newItem = new EmojiItem
                    {
                        Id = Guid.NewGuid().ToString(),
                        PId = targetGroupId,
                        Type = "Emoji",
                        Source = destPath,
                        Order = order++,
                        Tags = "拖入的表情"
                    };

                    // 添加到内存集合
                    targetGroup.Children.Add(newItem);

                    // 保存到数据库
                    await _emojiService.InsertItemAsync(newItem);
                }
            }
        }

        [RelayCommand]
        private async Task ItemImageClick(EmojiItem item)
        {
            await SendMessageAsync(item);
        }

        [RelayCommand]
        private void ZoomOutItem_DragOver(DragEventArgs e)
        {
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

        [RelayCommand]
        private async void ZoomedOutItem_Drop(DragEventArgs e)
        {

            e.Handled = true;

            var deferral = e.GetDeferral();
            try
            {
                // 从DataContext获取目标组
                EmojiItemGroup targetGroup = null;
                if (e.OriginalSource is TextBlock textBlock &&
                    textBlock.DataContext is ICollectionViewGroup collectionGroup &&
                    collectionGroup.Group is EmojiItemGroup group)
                {
                    targetGroup = group;
                }

                if (targetGroup == null)
                    return;

                // 处理内部拖动（来自ZoomedInView）
                bool isInternalDrag = e.DataView.Properties.ContainsKey(DragDataKey);
                bool hasStorageItems = e.DataView.Contains(StandardDataFormats.StorageItems);
                bool hasPendingFiles = PendingImportFiles != null && PendingImportFiles.Count > 0;

                if (isInternalDrag)
                {
                    var itemId = e.DataView.Properties[DragDataKey] as string;
                    if (string.IsNullOrEmpty(itemId))
                        return;

                    var draggedItem = FindEmojiItemById(itemId);
                    if (draggedItem == null)
                        return;

                    await MoveItemToGroupAsync(draggedItem, targetGroup.Id);
                }
                // 处理外部文件导入
                else if (hasStorageItems)
                {
                    var items = await e.DataView.GetStorageItemsAsync();
                    if (items.Count > 0)
                    {
                        await ImportFilesAsync(items, targetGroup.Id);
                    }
                }
                else if (hasPendingFiles)
                {
                    await ImportFilesAsync(PendingImportFiles, targetGroup.Id);
                    PendingImportFiles = null;
                }
            }
            finally
            {
                deferral.Complete();
            }
        }
    }
}