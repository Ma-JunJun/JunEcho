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
using CommonModel.Common;
using CommonModel.Common.Navigation;
using CommonModel.Common.Enums;
using CommonModel.Theming;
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
using JunEcho.Localization;
using JunEcho.Model.Utility;

namespace JunEcho.ViewModel.Pages
{
    public partial class EmojiPageVM : ObservableObject, IDetachable
    {
        private bool _detached;
        private bool _loading;
        private bool _moving;
        private bool _importing;

        private readonly IEmojiService _emojiService;
        private readonly IWindowAdsorptionService _adsorptionService;
        private readonly IAdsorptionSettings _adsorptionSettings;
        private readonly INotificationService _notification;
        private readonly DispatcherQueue _dispatcherQueue;
        private readonly ILocalizationService _localization;

        /// <summary>本页提示的作用域。</summary>
        private static readonly string PageScope = ThemeKeys.Page(PageTag.EMOJI);

        // 拖动数据的key，用于区分来自ZoomedInView还是Explorer
        public  string DragDataKey  = "EmojiItem_FromZoomedInView";

        [ObservableProperty]
        private ObservableCollection<EmojiItemGroup> _itemGroups = [];

        [ObservableProperty]
        private EmojiItemGroup rightGroupItemData = new();

        [ObservableProperty]
        private EmojiItem rightGroupChildItemData = new();

        


        // 记录待导入的外部文件
        [ObservableProperty]
        private IReadOnlyList<IStorageItem> _pendingImportFiles ;

        /// <summary>
        /// Grouped view for SemanticZoom. Source is set to ItemGroups so the
        /// GridView sees one group per EmojiItemGroup, with Children as items.
        /// </summary>

        [ObservableProperty]
        private CollectionViewSource groupedView;

        public EmojiPageVM(IEmojiService? emojiService, IWindowAdsorptionService? adsorptionService, IAdsorptionSettings? adsorptionSettings, INotificationService? notification, DispatcherQueue? dispatcherQueue, ILocalizationService localization)
        {
            _emojiService = emojiService is null ? throw new ArgumentNullException(nameof(emojiService)) : emojiService;
            _adsorptionService = adsorptionService ?? throw new ArgumentNullException(nameof(adsorptionService));
            _adsorptionSettings = adsorptionSettings ?? throw new ArgumentNullException(nameof(adsorptionSettings));
            _notification = notification ?? throw new ArgumentNullException(nameof(notification));
            _dispatcherQueue = dispatcherQueue ?? throw new ArgumentNullException(nameof(dispatcherQueue));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));

            GroupedView = new CollectionViewSource
            {
                IsSourceGrouped = true,
                ItemsPath = new PropertyPath(nameof(EmojiItemGroup.Children)),
                Source = _itemGroups
            };
        }

        /// <summary>页面退订：本 VM 没有外部订阅，仅保持幂等契约。</summary>
        public void Detach()
        {
            if (_detached)
            {
                return;
            }

            _detached = true;
        }


        /// <summary>
        /// 从数据库异步加载 Emoji 分组数据，页面 Loaded 事件触发。
        /// 在途或已退订时短路；await 返回后若页面已 Detach，不再写 UI。
        /// </summary>
        public async Task LoadAsync()
        {
            if (_detached || _loading)
            {
                return;
            }

            _loading = true;
            try
            {
                var groups = await _emojiService.LoadGroupsAsync();

                if (_detached)
                {
                    return;
                }

                // 重新连接 Source（页面重新加载时确保分组视图指向当前集合）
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
            finally
            {
                _loading = false;
            }
        }

        /// <summary>
        /// 发送表情：复制文件到剪贴板，然后粘贴到目标窗口
        /// </summary>
        public async Task SendMessageAsync(EmojiItem item)
        {
            if (_detached || item == null)
                return;

            // 纯操作反馈（被拦截），统一走全局通知。
            if (!_adsorptionSettings.AdsorptionState)
            {
                _notification.Show(new NoticeRequest(
                    NoticeLevel.Warning,
                    _localization.Get("Emoji_EnableAdsorption"),
                    _localization.Get("Common_SendFailed"),
                    DedupeKey: "emoji.send.no-adsorption",
                    Scope: PageScope));
                return;
            }

            if (string.IsNullOrEmpty(item.Source) || !File.Exists(item.Source))
            {
                _notification.Show(new NoticeRequest(
                    NoticeLevel.Error,
                    _localization.Get("Emoji_FileMissing"),
                    _localization.Get("Common_SendFailed"),
                    DedupeKey: "emoji.send.missing",
                    Scope: PageScope));
                return;
            }

            // 获取目标窗口句柄
            var targetHwnd = _adsorptionService.ActiveTarget?.CaretHwnd ?? IntPtr.Zero;

            // 调用ClipboardSender发送文件
            var success = await ClipboardSender.SendFileAsync(item.Source, targetHwnd);

            if (_detached)
            {
                return;
            }

            if (success)
            {
                // 成功不打扰用户，但仍走通知通道
                _notification.Show(new NoticeRequest(
                    NoticeLevel.Success,
                    _localization.Get("Emoji_Sent"),
                    _localization.Get("Common_SendSuccess"),
                    DedupeKey: "emoji.send.success",
                    Scope: PageScope,
                    Silent: true));
                return;
            }

            _notification.Show(new NoticeRequest(
                NoticeLevel.Error,
                _localization.Get("Emoji_SendError"),
                _localization.Get("Common_SendFailed"),
                DedupeKey: "emoji.send.failed",
                Scope: PageScope));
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

            // 从内存中移除，文件与数据库记录由服务清理
            ItemGroups.Remove(group);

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

            // 从内存中移除，文件与数据库记录由服务清理
            foreach (var group in ItemGroups)
            {
                if (group.Children.Contains(item))
                {
                    group.Children.Remove(item);
                    break;
                }
            }

            await _emojiService.DeleteItemAsync(itemId);
        }

        /// <summary>
        /// 将EmojiItem移动到目标组
        /// </summary>
        public async Task MoveItemToGroupAsync(EmojiItem draggedItem, string targetGroupId)
        {
            if (_detached || _moving || draggedItem == null || string.IsNullOrEmpty(targetGroupId))
                return;

            _moving = true;
            try
            {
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

                // 父级已写入后必须把两组的补序跑完：中途 Detach 也继续，
                // 否则数据库会停在“父级已变、Order 只补了一半”的不一致状态。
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
            finally
            {
                _moving = false;
            }
        }

        /// <summary>
        /// 导入外部文件到指定组
        /// </summary>
        public async Task ImportFilesAsync(IReadOnlyList<IStorageItem> files, string targetGroupId)
        {
            if (_detached || _importing || files == null || files.Count == 0 || string.IsNullOrEmpty(targetGroupId))
                return;

            _importing = true;
            try
            {
                var targetGroup = ItemGroups.FirstOrDefault(g => g.Id == targetGroupId);
                if (targetGroup == null)
                    return;

                // 确保Emoji目录存在
                CommonModel.Common.AppDataPaths.EnsureDirectories();

                int order = targetGroup.Children.Count;

                foreach (var file in files)
                {
                    if (_detached)
                    {
                        return;
                    }

                    if (file is StorageFile storageFile)
                    {
                        // 格式判断统一走公共层
                        if (!storageFile.Name.IsSupportedImage())
                            continue;

                        string destPath;

                        // 使用Stream读取文件，不依赖文件路径
                        using var stream = await storageFile.OpenStreamForReadAsync();

                        // webp格式需要转换（静态->png，动画->gif）
                        if (storageFile.Name.IsWebp())
                        {
                            destPath = await stream.ConvertWebpFromStreamAsync(CommonModel.Common.AppDataPaths.Emoji);
                        }
                        else
                        {
                            // 复制文件到AppDataPaths.Emoji目录
                            var destFileName = $"{Guid.NewGuid()}{Path.GetExtension(storageFile.Name)}";
                            destPath = System.IO.Path.Combine(CommonModel.Common.AppDataPaths.Emoji, destFileName);

                            using var destStream = File.Create(destPath);
                            await stream.CopyToAsync(destStream);
                        }

                        // 文件准备期间页面可能已退订：不再把新项写进旧页面的集合。
                        if (_detached)
                        {
                            return;
                        }

                        // 创建EmojiItem
                        var newItem = new EmojiItem
                        {
                            Id = Guid.NewGuid().ToString(),
                            PId = targetGroupId,
                            Type = "Emoji",
                            Source = destPath,
                            Order = order++,
                            Tags = _localization.Get("Emoji_DefaultDroppedTag")
                        };

                        // 添加到内存集合
                        targetGroup.Children.Add(newItem);

                        // 保存到数据库
                        await _emojiService.InsertItemAsync(newItem);
                    }
                }
            }
            finally
            {
                _importing = false;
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
                e.DragUIOverride.Caption = isFromZoomedInView ? _localization.Get("Emoji_DragMoveToGroup") : _localization.Get("Emoji_DragImportToGroup");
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