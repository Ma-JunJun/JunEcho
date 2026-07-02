using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

using System.Diagnostics;

using Windows.ApplicationModel.DataTransfer;

namespace JunEcho.Views.Pages
{
    public sealed partial class EmojiPage : Page
    {
        private readonly EmojiPageVM ViewModel = App.Current.Services.GetService<EmojiPageVM>();

        public EmojiPage()
        {
            InitializeComponent();
            this.DataContext = ViewModel;
            this.Loaded += EmojiPage_Loaded;
            this.Unloaded += EmojiPage_Unloaded;
            Debug.WriteLine("EmojiPage Initialized");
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

            // 置空每个 EmojiItem.Source，切断 Converter 创建的 BitmapImage 引用
            foreach (var group in ViewModel.ItemGroups)
            {
                foreach (var item in group.Children)
                {
                    item.Source = null;
                }
            }

            // 断开 CollectionViewSource，让 GridView/ListView 释放整个 UI 树
            ViewModel.GroupedView.Source = null;
            ViewModel.ItemGroups.Clear();
        }

        private void GridView_DragEnter(object sender, DragEventArgs e)
        {
            e.AcceptedOperation = DataPackageOperation.Move;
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
    }
}