using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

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
            // 清除 UI 元素中的 Image.Source，释放 BitmapImage 引用
            var gridView = zoomView.ZoomedInView as GridView;
            if (gridView != null)
            {
                foreach (var item in gridView.Items)
                {
                    if (gridView.ContainerFromItem(item) is GridViewItem container &&
                        container.ContentTemplateRoot is FrameworkElement root)
                    {
                        ClearImageSources(root);
                    }
                }
            }

            ViewModel?.ItemGroups.Clear();
        }

        private static void ClearImageSources(DependencyObject parent)
        {
            if (parent is Image image)
            {
                image.Source = null;
                return;
            }

            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is Image img)
                    img.Source = null;
                else
                    ClearImageSources(child);
            }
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