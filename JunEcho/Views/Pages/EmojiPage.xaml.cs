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
        }

        private void GridView_DragEnter(object sender, DragEventArgs e)
        { 
            e.AcceptedOperation = DataPackageOperation.Move;
        }

        private void zoomView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            //显示Group的右键菜单
            ((MenuFlyout)Resources["GroupFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
        }

        private void zoomViewItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            //显示item的右键菜单。
            ((MenuFlyout)Resources["GroupItemFlyout"]).ShowAt(zoomView, new FlyoutShowOptions { Position = e.GetPosition(zoomView) });
            //已经是最底级别了，识别到了就处理，不允许向上发送，菜单项冲突。
            e.Handled = true;
        }
    }
}
