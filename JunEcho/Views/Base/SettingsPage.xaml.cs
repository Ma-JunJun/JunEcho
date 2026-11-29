using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using CommonModel.Common.Navigation;
using CommonModel.Theming;

using CommonModel.Common;
using JunEcho.Localization;
using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.Threading;
using JunEcho.ViewModel.Pages;

using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;

using Windows.UI.Core;

using Win32Library.Window;

namespace JunEcho.Views.Base
{
    /// <summary>
    /// 外观设置页：皮肤、窗口背景/透明、控件级颜色、字体与实时预览。
    /// 只操作 IThemeService 暴露的契约；具体控件外观由 Styles/Pages/SettingsPageStyle.xaml 负责。
    /// 主题作用域由 theming:ThemeScope.Region 声明式挂载（Loaded 立即下发、Unloaded 自动退订）。
    /// </summary>
    public sealed partial class SettingsPage : Page, IFrameLeaveGuard, IPageViewModelHost, IDetachable
    {
        // ==== 临时诊断（实验用，默认关闭；JUNECHO_LAYOUT_DIAG=1 时把布局数值写入 %TEMP%\junecho_layout_diag.txt）====
        private static readonly bool LayoutDiagEnabled = string.Equals(
            Environment.GetEnvironmentVariable("JUNECHO_LAYOUT_DIAG"), "1", StringComparison.Ordinal);

        private static readonly string LayoutDiagPath =
            Path.Combine(Path.GetTempPath(), "junecho_layout_diag.txt");

        private string _lastLayoutSignature = string.Empty;
        // ==== 临时诊断结束 ====

        public SettingsPageVM ViewModel { get; }

        object? IPageViewModelHost.ViewModel => ViewModel;

        // 离开确认单飞：多个入口（导航/关窗/托盘）同时询问时复用同一个任务。
        // 任务由调用方清理，避免把 faulted task 永久缓存；下一次询问可自愈。
        private Task<bool>? _leaveTask;
        private bool _forceLeave;
        private bool _detached;
        private bool _layoutDiagActive;
        private readonly ILocalizationService _localization;

        // 字体输入框编辑态：清空只是显示层行为，不改工作副本、不置脏。
        private string _fontQueryBeforeEdit = string.Empty;
        private bool _fontEditActive;
        private bool _fontSuggestionsSuppressed;
        private bool _programmaticFontWrite;
        private int _fontEditVersion;
        private FontFamilyOption? _pendingFont;

        public SettingsPage(SettingsPageVM viewModel, ILocalizationService localization)
        {
            ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));

            InitializeComponent();
            DataContext = ViewModel;

            // Esc 可能在 AutoSuggestBox 内部被处理，用 handledEventsToo 兜住。
            FontPicker.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(FontPicker_KeyDown), true);
            FontPicker.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(FontPicker_PointerPressed), true);

            Loaded += SettingsPage_Loaded;
        }

        private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
        {
            // 首帧 TwoWay 绑定会把 Slider/NumberBox 的初始值回写一次，延后一帧清掉误判的脏标记。
            UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Low, ViewModel.ResetDirtyState);

            // 字体目录异步加载：不阻塞首屏，加载完成后自动填充下拉。
            _ = ViewModel.LoadFontCatalogAsync();

            // 窗口绑定：话术页名称按当前数据解析，失效页在行内直接重选。
            ViewModel.LoadScriptPageBindings();

            if (LayoutDiagEnabled)
            {
                StartLayoutDiagnostics();
            }
        }

        private async System.Threading.Tasks.Task<ContentDialogResult> ShowUnsavedDialogAsync()
        {
            var dialog = new ContentDialog
            {
                Title = _localization.Get("SettingsPage_UnsavedDialog_Title"),
                Content = _localization.Get("SettingsPage_UnsavedDialog_Message"),
                PrimaryButtonText = _localization.Get("SettingsPage_UnsavedDialog_SaveAndLeave"),
                SecondaryButtonText = _localization.Get("SettingsPage_UnsavedDialog_Discard"),
                CloseButtonText = _localization.Get("Common_Cancel"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = XamlRoot
            };

            return await dialog.ShowThemedAsync(ThemeScope.GetHost(this));
        }

        /// <summary>供导航层在换页/隐藏/关闭前复用同一套未保存确认；并发询问复用同一个任务。</summary>
        public async System.Threading.Tasks.Task<bool> TryLeaveAsync()
        {
            if (!ViewModel.IsDirty)
            {
                _forceLeave = false;
                return true;
            }

            if (!IsLoaded || XamlRoot is null)
            {
                // 弹窗不可用时不阻塞外壳：记录一次强制放行，由导航层消费。
                Debug.WriteLine("[settings] 页面未加载或 XamlRoot 缺失，无法显示离开确认；允许强制关闭。");
                _forceLeave = true;
                return false;
            }

            var task = _leaveTask;
            if (task is null)
            {
                try
                {
                    task = ConfirmLeaveAsync();
                }
                catch (Exception ex)
                {
                    // 对话框同步抛出时不留缓存，下一次询问重新尝试。
                    Debug.WriteLine($"[settings] 离开确认未能启动：{ex.GetType().Name}：{ex.Message}");
                    _leaveTask = null;
                    return false;
                }

                _leaveTask = task;
            }

            try
            {
                return await task;
            }
            catch (Exception ex)
            {
                // 调用方清理 faulted task：本次失败返回 false，下一次询问重新弹窗。
                Debug.WriteLine($"[settings] 离开确认失败：{ex.GetType().Name}：{ex.Message}");
                return false;
            }
            finally
            {
                if (ReferenceEquals(_leaveTask, task))
                {
                    _leaveTask = null;
                }
            }
        }

        /// <summary>弹窗不可用时，外壳可消费一次强制放行；强制离开等同放弃未保存修改。</summary>
        public bool TryTakeForceLeave()
        {
            if (!_forceLeave)
            {
                return false;
            }

            _forceLeave = false;
            ViewModel.DiscardUnsavedPreview();
            return true;
        }

        private async System.Threading.Tasks.Task<bool> ConfirmLeaveAsync()
        {
            var result = await ShowUnsavedDialogAsync();
            if (result == ContentDialogResult.None)
            {
                return false;
            }

            if (result == ContentDialogResult.Primary)
            {
                ViewModel.CommitCommand.Execute(null);
            }
            else
            {
                ViewModel.DiscardUnsavedPreview();
            }

            return true;
        }

        // ==== 临时诊断（实验用）====
        private void StartLayoutDiagnostics()
        {
            if (_layoutDiagActive)
            {
                return;
            }

            _layoutDiagActive = true;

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
                var originX = 0;
                var originY = 0;
                if (!WindowHelper.ClientToScreen(hwnd, ref originX, ref originY))
                {
                    return "n/a";
                }

                var topLeft = WindowOpacityBox.TransformToVisual(null).TransformPoint(new Windows.Foundation.Point(0d, 0d));
                var bottomRight = WindowOpacityBox.TransformToVisual(null).TransformPoint(
                    new Windows.Foundation.Point(WindowOpacityBox.ActualWidth, WindowOpacityBox.ActualHeight));

                return "[" + F(originX + topLeft.X * scale) + "," + F(originY + topLeft.Y * scale) + ","
                    + F(originX + bottomRight.X * scale) + "," + F(originY + bottomRight.Y * scale) + "]";
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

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

        /// <summary>页级退订：只解绑本页挂接的视图事件，主题作用域由声明式 Region 管理。</summary>
        public void Detach()
        {
            if (_detached)
            {
                return;
            }

            _detached = true;
            Loaded -= SettingsPage_Loaded;
            FontPicker.RemoveHandler(UIElement.KeyDownEvent, new KeyEventHandler(FontPicker_KeyDown));
            FontPicker.RemoveHandler(UIElement.PointerPressedEvent, new PointerEventHandler(FontPicker_PointerPressed));

            if (_layoutDiagActive)
            {
                _layoutDiagActive = false;
                LayoutUpdated -= OnLayoutDiagnosticsUpdated;
                PageScroll.ViewChanged -= OnLayoutDiagnosticsScrollViewChanged;
                ViewModel.PropertyChanged -= OnLayoutDiagnosticsViewModelPropertyChanged;
            }
        }

        /// <summary>删除一条窗口绑定。</summary>
        private void RemoveScriptPageBinding_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: SettingsScriptPageBindingRow row })
            {
                ViewModel.RemoveScriptPageBinding(row);
            }
        }

        /// <summary>点选预置配色方案：整套写入当前皮肤并立即预览。</summary>
        private void PalettePreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: PalettePresetOption option })
            {
                ViewModel.ApplyPalettePreset(option);
            }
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
                _localization.Get("SettingsPage_DeleteSkinDialog_Title"),
                _localization.Get("SettingsPage_DeleteSkinDialog_Message"),
                _localization.Get("Common_Delete.Content"));

            if (confirmed)
            {
                ViewModel.DeleteProfileCommand.Execute(null);
            }
        }

        private void RemoveBlacklistEntry_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: string entry })
            {
                ViewModel.RemoveBlacklistEntryCommand.Execute(entry);
            }
        }

        private void RemoveWhitelistEntry_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: string entry })
            {
                ViewModel.RemoveWhitelistEntryCommand.Execute(entry);
            }
        }

        private async void RestoreDefaults_Click(object sender, RoutedEventArgs e)
        {
            var confirmed = await ShowConfirmAsync(
                _localization.Get("SettingsPage_RestoreDialog_Title"),
                _localization.Get("SettingsPage_RestoreDialog_Message"),
                _localization.Get("SettingsPage_RestoreDialog_Confirm"));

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
                ViewModel.Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_ImportFailed_Title"),
                    _localization.Get("SettingsPage_ImportFailed_NotFound"),
                    "settings.import.failed");
            }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException)
            {
                ViewModel.Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_ImportFailed_Title"),
                    _localization.Get("SettingsPage_ImportFailed_InvalidJson"),
                    "settings.import.failed");
            }
            catch (Exception ex)
            {
                ViewModel.Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_ImportFailed_Title"),
                    GetErrorMessage(ex),
                    "settings.import.failed");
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
                picker.FileTypeChoices.Add(
                    _localization.Get("SettingsPage_ImportDialog_FileType"),
                    new List<string> { ".json" });

                var result = await picker.PickSaveFileAsync();
                if (result is null || string.IsNullOrWhiteSpace(result.Path))
                {
                    return;
                }

                ViewModel.ExportProfile(result.Path);
            }
            catch (ArgumentException)
            {
                ViewModel.Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_ExportFailed_Title"),
                    _localization.Get("SettingsPage_ExportFailed_NotFound"),
                    "settings.export.failed");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ViewModel.Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_ExportFailed_Title"),
                    _localization.Format("SettingsPage_ExportFailed_Write", GetErrorMessage(ex)),
                    "settings.export.failed");
            }
            catch (Exception ex)
            {
                ViewModel.Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_ExportFailed_Title"),
                    GetErrorMessage(ex),
                    "settings.export.failed");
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
                ViewModel.Notify(
                    NoticeLevel.Error,
                    _localization.Get("SettingsPage_ImportFailed_Title"),
                    GetErrorMessage(ex),
                    "settings.background-image.failed");
            }
        }

        /// <summary>字体建议随输入过滤。</summary>
        private void FontPicker_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            {
                // 程序化回写文本（选中/恢复）会触发 AutoSuggestBox 自动展开，必须压住。
                if (_programmaticFontWrite || _fontSuggestionsSuppressed)
                {
                    FontPicker.IsSuggestionListOpen = false;
                }

                return;
            }

            if (_fontSuggestionsSuppressed)
            {
                // 选中后到下一次真正聚焦前，任何文本变化都不允许再展开列表。
                FontPicker.IsSuggestionListOpen = false;
                return;
            }

            ViewModel.RefreshFontSuggestions(sender.Text);
        }

        /// <summary>获得焦点：清空显示文本并展开“最近/常用 + 其余”列表。</summary>
        private void FontPicker_GotFocus(object sender, RoutedEventArgs e)
        {
            if (_fontEditActive)
            {
                return;
            }

            BeginFontEdit();
        }

        /// <summary>已聚焦时再次点击输入框，同样清空并展开。</summary>
        private void FontPicker_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (_fontEditActive)
            {
                return;
            }

            BeginFontEdit();
        }

        private void BeginFontEdit()
        {
            _fontQueryBeforeEdit = ViewModel.FontQuery;
            _pendingFont = null;
            _fontEditActive = true;
            _fontSuggestionsSuppressed = false;
            _programmaticFontWrite = false;
            _fontEditVersion++;

            ViewModel.FontQuery = string.Empty;
            ViewModel.RefreshFontSuggestions(string.Empty);
            FontPicker.IsSuggestionListOpen = true;
        }

        private void EndFontEdit()
        {
            _fontEditActive = false;
            _pendingFont = null;
            _fontSuggestionsSuppressed = true;
            _fontEditVersion++;
            FontPicker.IsSuggestionListOpen = false;

            // 部分情况下 AutoSuggestBox 会在文本回写后异步再弹一次，这里补一次关闭。
            UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Low, () =>
            {
                if (_fontSuggestionsSuppressed)
                {
                    FontPicker.IsSuggestionListOpen = false;
                }
            });
        }

        /// <summary>上下键移动仅记录候选，不写入、不置脏；回车或点击才提交。</summary>
        private void FontPicker_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        {
            _pendingFont = args.SelectedItem as FontFamilyOption;
        }

        private void FontPicker_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        {
            var option = args.ChosenSuggestion as FontFamilyOption ?? _pendingFont;
            if (option is not null)
            {
                WriteFontProgrammatically(() => ViewModel.ApplyFontOption(option));
                EndFontEdit();
                return;
            }

            var matched = false;
            WriteFontProgrammatically(() => matched = ViewModel.SubmitFontQuery(sender.Text));
            if (matched)
            {
                EndFontEdit();
                return;
            }

            RestoreFontQuery();
        }

        /// <summary>Esc / 未选择就失焦：恢复编辑前的显示文本，不触发预览。</summary>
        private void FontPicker_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != Windows.System.VirtualKey.Escape || !_fontEditActive)
            {
                return;
            }

            RestoreFontQuery();
            e.Handled = true;
        }

        private void FontPicker_LostFocus(object sender, RoutedEventArgs e)
        {
            var version = _fontEditVersion;
            UiThread.TryPost(DispatcherQueue, DispatcherQueuePriority.Low, () =>
            {
                if (version != _fontEditVersion)
                {
                    return;
                }

                if (FontPicker.FocusState != FocusState.Unfocused || FontPicker.IsSuggestionListOpen)
                {
                    return;
                }

                if (_fontEditActive)
                {
                    RestoreFontQuery();
                }
            });
        }

        private void RestoreFontQuery()
        {
            WriteFontProgrammatically(() => ViewModel.FontQuery = _fontQueryBeforeEdit);
            EndFontEdit();
        }

        /// <summary>程序化写入文本期间置位，TextChanged 不展开建议。</summary>
        private void WriteFontProgrammatically(Action write)
        {
            _programmaticFontWrite = true;
            try
            {
                write();
            }
            finally
            {
                _programmaticFontWrite = false;
            }
        }

        private WindowId GetWindowId()
        {
            var environment = XamlRoot?.ContentIslandEnvironment;
            if (environment is null)
            {
                throw new InvalidOperationException(_localization.Get("SettingsPage_PageNotLoaded"));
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
                CloseButtonText = _localization.Get("Common_Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot
            };

            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }

        private string GetErrorMessage(Exception exception)
        {
            if (LocalizableError.TryGet(exception, out var key, out var arguments))
            {
                return _localization.Format(key, arguments);
            }

            // 未附带资源键的异常不把原文直接展示给用户；原文只写诊断日志。
            Debug.WriteLine($"[settings] 未本地化的错误：{exception.GetType().Name}：{exception.Message}");
            return _localization.Get("Common_OperationFailed");
        }
    }
}
