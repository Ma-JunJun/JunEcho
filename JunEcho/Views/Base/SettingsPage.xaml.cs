using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;

using CommonModel.Theming;

using JunEcho.Theming;
using JunEcho.ViewModel.Pages;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;

using Windows.UI.Core;

namespace JunEcho.Views.Base
{
    /// <summary>
    /// 外观设置页：皮肤、窗口背景/透明、控件级颜色、字体与实时预览。
    /// 只操作 IThemeService 暴露的契约；具体控件外观由 Styles/Pages/SettingsPageStyle.xaml 负责。
    /// 主题作用域由 theming:ThemeScope.Region 声明式挂载（Loaded 立即下发、Unloaded 自动退订）。
    /// </summary>
    public sealed partial class SettingsPage : Page
    {
        // ==== 临时诊断（实验用，默认关闭；JUNECHO_LAYOUT_DIAG=1 时把布局数值写入 %TEMP%\junecho_layout_diag.txt）====
        private static readonly bool LayoutDiagEnabled = string.Equals(
            Environment.GetEnvironmentVariable("JUNECHO_LAYOUT_DIAG"), "1", StringComparison.Ordinal);

        private static readonly string LayoutDiagPath =
            Path.Combine(Path.GetTempPath(), "junecho_layout_diag.txt");

        private string _lastLayoutSignature = string.Empty;
        // ==== 临时诊断结束 ====

        public SettingsPageVM ViewModel { get; }

        public SettingsPage()
        {
            ViewModel = new SettingsPageVM(
                App.Current.Services.GetRequiredService<IThemeService>(),
                App.Current.Services.GetRequiredService<IThemeBackgroundLibrary>());

            InitializeComponent();
            DataContext = ViewModel;

            Loaded += SettingsPage_Loaded;
            Unloaded += SettingsPage_Unloaded;
        }

        private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
        {
            // 首帧 TwoWay 绑定会把 Slider/NumberBox 的初始值回写一次，延后一帧清掉误判的脏标记。
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, ViewModel.ResetDirtyState);

            if (LayoutDiagEnabled)
            {
                StartLayoutDiagnostics();
            }
        }

        // ==== 临时诊断（实验用）====
        private void StartLayoutDiagnostics()
        {
            try
            {
                File.WriteAllText(LayoutDiagPath, string.Empty);
            }
            catch (IOException)
            {
                // 诊断文件不可写时放弃采集，不影响页面功能。
            }

            LayoutUpdated += OnLayoutDiagnosticsUpdated;
            PageScroll.ViewChanged += OnLayoutDiagnosticsScrollViewChanged;
            ViewModel.PropertyChanged += OnLayoutDiagnosticsViewModelPropertyChanged;

            DumpLayout("LOADED", force: true);
        }

        private void OnLayoutDiagnosticsUpdated(object? sender, object e) => DumpLayout("LAYOUT");

        private void OnLayoutDiagnosticsScrollViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
            => DumpLayout(e.IsIntermediate ? "SCROLL~" : "SCROLL");

        private void OnLayoutDiagnosticsViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.Equals(e.PropertyName, nameof(SettingsPageVM.WindowOpacity), StringComparison.Ordinal))
            {
                DumpLayout("VM-OPACITY", force: true);
            }
        }

        private void DumpLayout(string tag, bool force = false)
        {
            try
            {
                var text = BuildLayoutSnapshot();
                if (!force && string.Equals(text, _lastLayoutSignature, StringComparison.Ordinal))
                {
                    return;
                }

                _lastLayoutSignature = text;
                File.AppendAllText(LayoutDiagPath, tag + " " + text + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception)
            {
                // 诊断代码不影响页面；写失败即静默。
            }
        }

        private string BuildLayoutSnapshot()
        {
            var builder = new StringBuilder();
            var scale = XamlRoot?.RasterizationScale ?? 1d;

            builder.Append("op=").Append(ViewModel.WindowOpacity.ToString("0.###", CultureInfo.InvariantCulture));
            builder.Append(" pct='").Append(ViewModel.WindowOpacityText).Append('\'');
            builder.Append(" scale=").Append(scale.ToString("0.##", CultureInfo.InvariantCulture));

            builder.Append(" win=").Append(DescribeAppWindow());

            if (XamlRoot is not null)
            {
                builder.Append(" xamlRoot=").Append(F(XamlRoot.Size.Width)).Append('x').Append(F(XamlRoot.Size.Height));
            }

            builder.Append(" ancestors=");
            AppendAncestors(builder);

            var rootPoint = LayoutRoot.TransformToVisual(null).TransformPoint(new Windows.Foundation.Point(0d, 0d));
            builder.Append(" root=[w=").Append(F( LayoutRoot.ActualWidth))
                .Append(" x=").Append(F(rootPoint.X))
                .Append(" y=").Append(F(rootPoint.Y)).Append(']');

            builder.Append(" scroll[vw=").Append(F(PageScroll.ViewportWidth))
                .Append(" ext=").Append(F(PageScroll.ExtentWidth))
                .Append(" off=").Append(F(PageScroll.HorizontalOffset))
                .Append(" voff=").Append(F(PageScroll.VerticalOffset)).Append(']');

            if (ContentPanel is not null)
            {
                var panelPoint = ContentPanel.TransformToVisual(PageScroll).TransformPoint(new Windows.Foundation.Point(0d, 0d));
                builder.Append(" panel[w=").Append(F(ContentPanel.ActualWidth))
                    .Append(" ds=").Append(F(ContentPanel.DesiredSize.Width))
                    .Append(" x=").Append(F(panelPoint.X)).Append(']');
            }

            if (OpacityRow is not null)
            {
                var rowPoint = OpacityRow.TransformToVisual(PageScroll).TransformPoint(new Windows.Foundation.Point(0d, 0d));
                builder.Append(" opRow[w=").Append(F(OpacityRow.ActualWidth))
                    .Append(" ds=").Append(F(OpacityRow.DesiredSize.Width))
                    .Append(" x=").Append(F(rowPoint.X)).Append(']');
            }

            if (WindowOpacityBox is not null)
            {
                var boxPoint = WindowOpacityBox.TransformToVisual(PageScroll).TransformPoint(new Windows.Foundation.Point(0d, 0d));
                builder.Append(" box[w=").Append(F(WindowOpacityBox.ActualWidth))
                    .Append(" ds=").Append(F(WindowOpacityBox.DesiredSize.Width))
                    .Append(" x=").Append(F(boxPoint.X)).Append(']');

                builder.Append(" screen=").Append(DescribeBoxScreenRect(scale));
            }

            if (ContentPanel is not null)
            {
                builder.Append(" cards=");
                var index = 0;
                foreach (var child in ContentPanel.Children)
                {
                    if (child is FrameworkElement element)
                    {
                        var childPoint = element.TransformToVisual(PageScroll).TransformPoint(new Windows.Foundation.Point(0d, 0d));
                        builder.Append('#').Append(index)
                            .Append("[w=").Append(F(element.ActualWidth))
                            .Append(" x=").Append(F(childPoint.X)).Append("];");
                    }
                    index++;
                }
            }

            return builder.ToString();
        }

        /// <summary>记录 LayoutRoot 到窗口根的每一层实际宽度与 X，用于定位超宽约束来源。</summary>
        private void AppendAncestors(StringBuilder builder)
        {
            var current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(LayoutRoot) as FrameworkElement;
            var depth = 0;
            while (current is not null && depth < 12)
            {
                var point = current.TransformToVisual(null).TransformPoint(new Windows.Foundation.Point(0d, 0d));
                builder.Append(depth).Append(':').Append(current.GetType().Name)
                    .Append("[w=").Append(F(current.ActualWidth))
                    .Append(" x=").Append(F(point.X))
                    .Append(" ha=").Append(current.HorizontalAlignment).Append("];");

                current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(current) as FrameworkElement;
                depth++;
            }
        }

        private string DescribeBoxScreenRect(double scale)
        {
            try
            {
                var environment = XamlRoot?.ContentIslandEnvironment;
                if (environment is null)
                {
                    return "n/a";
                }

                nint hwnd = Microsoft.UI.Win32Interop.GetWindowFromWindowId(environment.AppWindowId);
                var origin = default(NativePoint);
                if (!ClientToScreen(hwnd, ref origin))
                {
                    return "n/a";
                }

                var topLeft = WindowOpacityBox.TransformToVisual(null).TransformPoint(new Windows.Foundation.Point(0d, 0d));
                var bottomRight = WindowOpacityBox.TransformToVisual(null).TransformPoint(
                    new Windows.Foundation.Point(WindowOpacityBox.ActualWidth, WindowOpacityBox.ActualHeight));

                return "[" + F(origin.X + topLeft.X * scale) + "," + F(origin.Y + topLeft.Y * scale) + ","
                    + F(origin.X + bottomRight.X * scale) + "," + F(origin.Y + bottomRight.Y * scale) + "]";
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ClientToScreen(nint hWnd, ref NativePoint point);

        private string DescribeAppWindow()
        {
            try
            {
                var environment = XamlRoot?.ContentIslandEnvironment;
                if (environment is null)
                {
                    return "n/a";
                }

                var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(environment.AppWindowId);
                var position = appWindow.Position;
                var size = appWindow.Size;
                return "(" + position.X + "," + position.Y + ") " + size.Width + "x" + size.Height;
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

        private static string F(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
        // ==== 临时诊断结束 ====

        private void SettingsPage_Unloaded(object sender, RoutedEventArgs e)
        {
            ViewModel.DiscardUnsavedPreview();
        }

        /// <summary>ColorPicker 弹层不在窗口视觉树内，打开后补一次主题下发。</summary>
        private void ColorPickerFlyout_Opened(object? sender, object e)
        {
            ThemeScope.GetHost(this)?.ApplyPopupsDeferred();
        }

        /// <summary>百分比数字框滚轮调值：默认步长 1，按住 Shift 采用大步长 10；同时拦截页面滚动。</summary>
        private void PercentNumberBox_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
        {
            if (sender is not NumberBox box)
            {
                return;
            }

            var delta = e.GetCurrentPoint(box).Properties.MouseWheelDelta;
            if (delta == 0)
            {
                return;
            }

            var shiftDown = (InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift) & CoreVirtualKeyStates.Down)
                == CoreVirtualKeyStates.Down;
            var step = shiftDown ? box.LargeChange : box.SmallChange;
            if (double.IsNaN(step) || step <= 0d)
            {
                step = 1d;
            }

            var current = double.IsNaN(box.Value) ? box.Minimum : box.Value;
            box.Value = Math.Clamp(current + (delta > 0 ? step : -step), box.Minimum, box.Maximum);
            e.Handled = true;
        }

        private async void DeleteProfile_Click(object sender, RoutedEventArgs e)
        {
            var confirmed = await ShowConfirmAsync(
                "删除皮肤",
                "确定删除当前皮肤吗？此操作不可撤销。",
                "删除");

            if (confirmed)
            {
                ViewModel.DeleteProfileCommand.Execute(null);
            }
        }

        private async void RestoreDefaults_Click(object sender, RoutedEventArgs e)
        {
            var confirmed = await ShowConfirmAsync(
                "恢复默认",
                "将丢弃全部自定义皮肤并恢复内置皮肤，确定继续吗？",
                "恢复");

            if (confirmed)
            {
                ViewModel.RestoreDefaults();
            }
        }

        private async void ImportProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new FileOpenPicker(GetWindowId());
                picker.FileTypeFilter.Add(".json");

                var result = await picker.PickSingleFileAsync();
                if (result is null || string.IsNullOrWhiteSpace(result.Path))
                {
                    return;
                }

                ViewModel.ImportProfile(result.Path);
            }
            catch (FileNotFoundException)
            {
                ViewModel.MessageInfo.ShowMessage("导入失败", "皮肤文件不存在。", InfoBarSeverity.Error);
            }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException)
            {
                ViewModel.MessageInfo.ShowMessage("导入失败", "皮肤文件内容无效（JSON 解析失败）。", InfoBarSeverity.Error);
            }
            catch (Exception ex)
            {
                ViewModel.MessageInfo.ShowMessage("导入失败", ex.Message, InfoBarSeverity.Error);
            }
        }

        private async void ExportProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new FileSavePicker(GetWindowId())
                {
                    SuggestedFileName = ViewModel.SuggestedExportName
                };
                picker.FileTypeChoices.Add("JunEcho 皮肤", new List<string> { ".json" });

                var result = await picker.PickSaveFileAsync();
                if (result is null || string.IsNullOrWhiteSpace(result.Path))
                {
                    return;
                }

                ViewModel.ExportProfile(result.Path);
            }
            catch (ArgumentException)
            {
                ViewModel.MessageInfo.ShowMessage("导出失败", "要导出的皮肤不存在。", InfoBarSeverity.Error);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ViewModel.MessageInfo.ShowMessage("导出失败", "无法写入目标文件：" + ex.Message, InfoBarSeverity.Error);
            }
            catch (Exception ex)
            {
                ViewModel.MessageInfo.ShowMessage("导出失败", ex.Message, InfoBarSeverity.Error);
            }
        }

        private async void PickBackgroundImage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new FileOpenPicker(GetWindowId());
                foreach (var extension in new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" })
                {
                    picker.FileTypeFilter.Add(extension);
                }

                var result = await picker.PickSingleFileAsync();
                if (result is null || string.IsNullOrWhiteSpace(result.Path))
                {
                    return;
                }

                ViewModel.SetBackgroundImage(result.Path);
            }
            catch (Exception ex)
            {
                ViewModel.MessageInfo.ShowMessage("导入失败", ex.Message, InfoBarSeverity.Error);
            }
        }

        private void FontPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ComboBox { SelectedItem: string family })
            {
                ViewModel.FontFamily = family;
            }
        }

        private WindowId GetWindowId()
        {
            var environment = XamlRoot?.ContentIslandEnvironment;
            if (environment is null)
            {
                throw new InvalidOperationException("页面尚未加载，无法打开文件选择器。");
            }

            return environment.AppWindowId;
        }

        private async System.Threading.Tasks.Task<bool> ShowConfirmAsync(string title, string message, string primaryText)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = message,
                PrimaryButtonText = primaryText,
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot
            };

            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
    }
}
