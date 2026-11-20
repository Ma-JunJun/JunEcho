using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.ViewModel.Pages;

using CommonModel.Theming;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

using SqlClient.Entity;

using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;


using Windows.ApplicationModel.DataTransfer;
using System.Threading.Tasks;

namespace JunEcho.Views.Pages
{
    public sealed partial class ScriptPage : Page
    {
        public  ScriptPageVM ViewModel { get; set; } = App.Current.Services.GetService<ScriptPageVM>();

        private readonly ThemeScopeHost? _scope;

        public ScriptPage()
        {
            InitializeComponent();
            this.DataContext = ViewModel;
            treeView.AddHandler(UIElement.TappedEvent, new TappedEventHandler(treeView_Tapped), true);
            this.Unloaded += ScriptPage_Unloaded;

            var theme = App.Current.Services.GetService<IThemeService>();
            if (theme is not null)
                _scope = ThemeScope.Attach(this, theme, ThemeKeys.Page("script"));
        }

        private void ScriptPage_Unloaded(object sender, RoutedEventArgs e)
        {
            this.Unloaded -= ScriptPage_Unloaded;
            ViewModel.Detach();
            _scope?.Dispose();
            scriptNavigation.RightTapped -= scriptNavigation_RightTapped;
            treeViewHost.DragOver-= treeView_DragOver;
            treeViewHost.Drop -= treeView_Drop;
            treeViewHost.RightTapped += treeView_RightTapped;
            treeView.DragOver -= treeView_DragOver;
            treeView.Drop -= treeView_Drop;
            treeView.SelectionChanged -= treeView_SelectionChanged;
            treeView.DragItemsCompleted -= treeView_DragItemsCompleted;
            treeView.RightTapped-= treeView_RightTapped;
            this.DataContext = null;
            treeView.ItemsSource = null;
            ViewModel.Titles.Clear();
            ViewModel.RootChats.Clear();
            this.Bindings.StopTracking();
            ViewModel = null;
        }

        // ── Flyout Click handlers ──

        private async void NavEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectdItem == null) return;
            var text = await ShowDialog("编辑组", ViewModel.SelectdItem.DisplayName ?? "");
            if (text != null)
                await ViewModel.EditScriptAsync(ViewModel.SelectdItem, text);
        }

        private async void NavAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog("添加组", "");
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
                ? $"「{script.DisplayName}」下还有 {childCount} 条下属话术，删除脚本页会连带删除它们，且无法恢复。是否继续？"
                : $"确定删除「{script.DisplayName}」吗？删除后无法恢复。";

            FitDialogWidth(ConfirmDialog);
            if (await ConfirmDialog.ShowThemedAsync(_scope) != ContentDialogResult.Primary) return;
            await ViewModel.DeleteScriptAsync(script);
        }

        private async void ChatEditBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectedChat == null) return;
            var text = await ShowDialog("编辑话术", ViewModel.SelectedChat.CContent ?? "");
            if (text != null)
                await ViewModel.EditChatAsync(ViewModel.SelectedChat, text);
        }

        private async void ChatAddBtn_Click(object sender, RoutedEventArgs e)
        {
            var text = await ShowDialog("添加话术&组", "");
            if (text != null)
                await ViewModel.AddChatAsync(text);
        }

        private async Task<string?> ShowDialog(string title, string defaultText)
        {
            EditDialog.Title = title;
            EditTextBox.Text = defaultText;
            FitDialogWidth(EditDialog);
            var result = await EditDialog.ShowThemedAsync(_scope);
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
            _scope?.ApplyPopupsDeferred();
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
            _scope?.ApplyPopupsDeferred();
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
            _scope?.ApplyPopupsDeferred();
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
                e.DragUIOverride.Caption = "Drop to add";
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

    /// <summary>
    /// 在程序集加载时（App 构造、theme.Load 之前）登记 Script 页作用域，
    /// 保证 EnsureScopes 合并进皮肤且 ThemeResourceBridge 产出页级/实例级 token 键。
    /// </summary>
    internal static class ScriptThemeScopes
    {
        [ModuleInitializer]
        internal static void Register()
        {
            ThemeCatalog.RegisterScopes(
                regions:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.Page("script"), "脚本页")
                ],
                controls:
                [
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.navigation"), "脚本页-顶部导航"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.tree"), "脚本页-话术树"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.tree.text"), "脚本页-树节点文本"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.dialog"), "脚本页-编辑弹窗"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.confirmdialog"), "脚本页-删除确认弹窗"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.dialog.textbox"), "脚本页-编辑输入框"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.progress"), "脚本页-加载环"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.infobar"), "脚本页-提示条"),
                    new ThemeCatalog.ScopeDescriptor(ThemeKeys.ControlInstance("script.menu.item"), "脚本页-右键菜单项")
                ]);
        }
    }
}






