using CommonModel.Entities;

using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

using Windows.ApplicationModel.DataTransfer;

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

            foreach (var group in ViewModel.ItemGroups)
            {
                foreach (var item in group.Children)
                {
                    item.Source = null;
                }
            }

            ViewModel.GroupedView.Source = null;
            ViewModel.ItemGroups.Clear();
        }

        private void zoomView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            ((MenuFlyout)Resources["GroupFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
        }

        private void zoomViewItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            ((MenuFlyout)Resources["GroupItemFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
            e.Handled = true;
        }

        // ========== ZoomedInView 拖动逻辑 ==========

        /// <summary>
        /// 拖动开始：封装EmojiItem的ID + key标识
        /// </summary>
        private void EmojiListView_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
        {
            if (e.Items.Count > 0 && e.Items[0] is EmojiItem draggedItem)
            {
                // 封装数据：key + item ID
                e.Data.Properties.Add(DragDataKey, draggedItem.Id);
                e.Data.SetText(draggedItem.Id); // 兼容默认拖放
                e.Data.RequestedOperation = DataPackageOperation.Move;
                
                Debug.WriteLine($"[拖动开始] 项ID: {draggedItem.Id}, 所属组: {draggedItem.PId}");

                // 切换到ZoomedOutView
                zoomView.IsZoomedInViewActive = false;
                Debug.WriteLine("[拖动开始] 已切换到组标题视图");
            }
        }

        /// <summary>
        /// 拖动完成：切换回ZoomedInView，刷新数据
        /// </summary>
        private async void EmojiListView_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
        {
            zoomView.IsZoomedInViewActive = true;
            Debug.WriteLine("[拖动完成] 已切换回放大视图");

            if (args.DropResult == DataPackageOperation.Move)
            {
                await ViewModel.LoadAsync();
                Debug.WriteLine("[拖动完成] 数据已刷新");
            }
        }

        // ========== ZoomedOutView 拖放逻辑 ==========

        /// <summary>
        /// 组标题DragOver：只有来自ZoomedInView的拖动才接受
        /// </summary>
        private void ZoomedOutItem_DragOver(object sender, DragEventArgs e)
        {
            // 检查是否来自ZoomedInView
            bool isFromZoomedInView = e.DataView.Properties.ContainsKey(DragDataKey);
            
            if (isFromZoomedInView)
            {
                e.AcceptedOperation = DataPackageOperation.Move;
                e.DragUIOverride.Caption = "移动到此组";
                e.DragUIOverride.IsCaptionVisible = true;
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
            }
        }

        /// <summary>
        /// 组标题Drop：直接从DataContext获取目标组，执行移动
        /// </summary>
        private async void ZoomedOutItem_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;

            // 检查是否来自ZoomedInView
            if (!e.DataView.Properties.ContainsKey(DragDataKey))
                return;

            var deferral = e.GetDeferral();
            try
            {
                // 获取拖动的项ID
                var itemId = e.DataView.Properties[DragDataKey] as string;
                if (string.IsNullOrEmpty(itemId))
                    return;

                Debug.WriteLine($"[放置] 拖动的项ID: {itemId}");

                // 从DataContext获取目标组（ICollectionViewGroup -> Group -> EmojiItemGroup）
                if (sender is TextBlock textBlock && 
                    textBlock.DataContext is Microsoft.UI.Xaml.Data.ICollectionViewGroup collectionGroup &&
                    collectionGroup.Group is EmojiItemGroup targetGroup)
                {
                    Debug.WriteLine($"[放置] 目标组: {targetGroup.Group}");

                    // 找到被拖动的项
                    var draggedItem = ViewModel.FindEmojiItemById(itemId);
                    if (draggedItem == null)
                    {
                        Debug.WriteLine("[放置] 找不到被拖动的项");
                        return;
                    }

                    // 执行跨组移动
                    await ViewModel.MoveItemToGroupAsync(draggedItem, targetGroup.Id);
                    Debug.WriteLine($"[放置] 已将项移动到组: {targetGroup.Group}");
                }
                else
                {
                    Debug.WriteLine("[放置] 无法获取目标组");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[放置] 异常: {ex.Message}");
            }
            finally
            {
                deferral.Complete();
            }
        }
    }
}
