using JunEcho.Localization;
using JunEcho.Theming;
using JunEcho.ViewModel.Pages;

using CommonModel.Common.Navigation;
using CommonModel.Theming;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

using SqlClient.Entity;

using System;
using System.Linq;


using Windows.ApplicationModel.DataTransfer;
using System.Threading.Tasks;

namespace JunEcho.Views.Pages
{
    /// <summary>
    /// 话术页：ViewModel 由构造注入；主题作用域改为声明式挂载，
    /// 页面被 <c>ContentFailed</c> 回滚重新放入宿主时，<c>Loaded</c> 会自动重新挂载。
    /// </summary>
    public sealed partial class ScriptPage : Page, IPageViewModelHost, IDetachable
    {
        public ScriptPageVM ViewModel { get; }

        private readonly ILocalizationService _localization;

        object? IPageViewModelHost.ViewModel => ViewModel;

        public ScriptPage(ScriptPageVM viewModel, ILocalizationService localization)
        {
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));

            InitializeComponent();
            DataContext = ViewModel;
            treeView.AddHandler(UIElement.TappedEvent, new TappedEventHandler(treeView_Tapped), true);

            // 声明式主题作用域：Loaded 挂载、Unloaded 释放；回滚复用同一实例时无需手工恢复。
            ThemeScope.SetRegion(this, ThemeKeys.Page("script"));
        }

        /// <summary>页级退订：主题作用域由 <see cref="ThemeScope"/> 声明式管理，页面无额外页级资源。</summary>
        public void Detach()
        {
            // 声明式作用域在 Unloaded 自动释放；这里保持幂等空实现，供导航器统一调用。
        }

        // ── Flyout Click handlers ──

        private async void NavEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectdItem == null) return;
            var text = await ShowDialog(_localization.Get("Script_EditGroupTitle"), ViewModel.SelectdItem.DisplayName ?? "");
            if (text != null)
                await ViewModel.EditScriptAsync(ViewModel.SelectdItem, text);
        }

        private async void NavAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog(_localization.Get("Script_AddGroupTitle"), "");
            if (text != null)
                await ViewModel.AddScriptAsync(text);
        }

        private async void NavDeleteBtn_Click(object sender, RoutedEventArgs e)
        {
            var script = ViewModel.SelectdItem;
            if (script?.TagName == null) return;

            // 先只读统计，再弹确认；取消时不做任何写操作。
            var childCount = ViewModel.CountDescendantChats(script);
            ConfirmDialogText.Text = childCount > 0
                ? _localization.Format("Script_DeleteWithChildren", script.DisplayName, childCount)
                : _localization.Format("Script_DeleteSimple", script.DisplayName);

            FitDialogWidth(ConfirmDialog);
            if (await ConfirmDialog.ShowThemedAsync(ThemeScope.GetHost(this)) != ContentDialogResult.Primary) return;
            await ViewModel.DeleteScriptAsync(script);
        }

        private async void ChatEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectedChat == null) return;
            var text = await ShowDialog(_localization.Get("Script_EditChatTitle"), ViewModel.SelectedChat.CContent ?? "");
            if (text != null)
                await ViewModel.EditChatAsync(ViewModel.SelectedChat, text);
        }

        private async void ChatAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog(_localization.Get("Script_AddChatTitle"), "");
            if (text != null)
                await ViewModel.AddChatAsync(text);
        }

        private async Task<string?> ShowDialog(string title, string defaultText)
        {
            EditDialog.Title = title;
            EditTextBox.Text = defaultText;
            FitDialogWidth(EditDialog);
            var result = await EditDialog.ShowThemedAsync(ThemeScope.GetHost(this));
            return result == ContentDialogResult.Primary ? EditTextBox.Text : null;
        }

        /// <summary>
        /// 让弹窗宽度跟随当前可用宽度：ContentDialog 默认 MinWidth 为 320 DIP，
        /// 窗口被外壳收紧到 300 DIP 时会溢出裁切。这里按 XamlRoot 实际宽度夹取，
        /// 两侧各留 16 DIP 安全边距；不改任何固定阈值。
        /// </summary>
        private void FitDialogWidth(ContentDialog dialog)
        {
            var available = (XamlRoot?.Size.Width ?? 0d) - 32d;
            if (available <= 0d) return;

            dialog.MinWidth = 0d;
            dialog.MaxWidth = available;
        }

        // ── TreeView ──

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (args.AddedItems.FirstOrDefault() is not Chat chat) return;
            ViewModel.SelectedChat = chat;
        }

        private void treeView_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe || fe.DataContext is not Chat chat) return;
            ViewModel.OnChatTapped(chat);
        }

        private void treeViewHost_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            // Always show Chat flyout — Grid catches events even when TreeView is empty
            ((MenuFlyout)Resources["ChatContextFlyout"]).ShowAt(treeViewHost, new FlyoutShowOptions { Position = e.GetPosition(treeViewHost) });
            ThemeScope.GetHost(this)?.ApplyPopupsDeferred();
        }

        private void treeView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe) return;
            var chat = fe.DataContext as Chat;
            while (chat == null && fe != null)
            {
                var p = VisualTreeHelper.GetParent(fe) as FrameworkElement;
                chat = p?.DataContext as Chat; fe = p;
            }
            if (chat == null) return;
            ViewModel.SelectedChat = chat;
            ((MenuFlyout)Resources["ChatContextFlyout"]).ShowAt(treeView, new FlyoutShowOptions { Position = e.GetPosition(treeView) });
            ThemeScope.GetHost(this)?.ApplyPopupsDeferred();
        }

        private void scriptNavigation_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (e.OriginalSource is not FrameworkElement fe) return;
            var script = fe.DataContext as CommonModel.Entities.Navigation.Impl.NavigationItem;
            while (script == null && fe != null)
            {
                var p = VisualTreeHelper.GetParent(fe) as FrameworkElement;
                script = p?.DataContext as CommonModel.Entities.Navigation.Impl.NavigationItem; fe = p;
            }
            if (script == null) return;
            ViewModel.SelectdItem = script;
            ((MenuFlyout)Resources["NavContextFlyout"]).ShowAt(scriptNavigation, new FlyoutShowOptions { Position = e.GetPosition(scriptNavigation) });
            ThemeScope.GetHost(this)?.ApplyPopupsDeferred();
        }

        // ── Drag / Drop ──

        private async void treeView_DragItemsCompleted(TreeView sender, TreeViewDragItemsCompletedEventArgs args)
        {
            if (args.DropResult != DataPackageOperation.Move) return;
            foreach (var item in args.Items)
                if (item is Chat dragged) await ViewModel.OnNodeDroppedAsync(dragged);
        }

        private void treeView_DragOver(object sender, DragEventArgs e)
        {
            if (e.DataView.AvailableFormats.Contains(StandardDataFormats.Text))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                e.DragUIOverride.Caption = _localization.Get("Script_DragDropCaption");
                e.DragUIOverride.IsCaptionVisible = true;
                e.DragUIOverride.IsContentVisible = false;
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
            }
        }
  

        private async void treeView_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (!e.DataView.AvailableFormats.Contains(StandardDataFormats.Text)) return;
            var deferral = e.GetDeferral();
            try
            {
                var text = await e.DataView.GetTextAsync();
                if (string.IsNullOrWhiteSpace(text)) return;
                await ViewModel.AddChatAsync(text, null);
            }
            finally
            {
                deferral.Complete();
            }
        }
    }
}






