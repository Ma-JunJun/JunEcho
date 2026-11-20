using CommonModel.Theming;

using JunEcho.Services;
using JunEcho.Theming;
using JunEcho.ViewModel.Base;

using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

using Windows.Foundation;
using Windows.UI;

using Win32Library.Common.Core;
using Win32Library.Window;

using WinUIEx;

using VirtualKey = Windows.System.VirtualKey;

namespace JunEcho.Views.Base
{
    /// <summary>
    /// 超级输入浮窗：贴在目标窗口底部的无边框输入窗。
    /// 自身负责定位、跟随、输入、候选渲染、上屏与焦点保持；
    /// 创建与销毁由 BaseWindow 按“吸附状态 + 设置开关”协调。
    /// </summary>
    public sealed partial class SuperInputWindow : Window
    {
        private const int RefocusDelayMs = 120;

        private readonly SuperInputWindowVM _viewModel;
        private readonly CommonModel.Settings.IAppSettingsService _settings;
        private readonly IThemeService? _themeService;
        private readonly IWindowAppearanceApplier _windowAppearance = new WindowAppearanceHelper();
        private readonly HashSet<ListViewItem> _wiredItems = new();

        private ThemeScopeHost? _themeScope;
        private ThemeOverlaySurface? _surface;
        private ListViewItem? _hoveredItem;
        private ListViewItem? _pressedItem;

        private SolidColorBrush? _itemBackground;
        private SolidColorBrush? _itemHover;
        private SolidColorBrush? _itemPressed;
        private SolidColorBrush? _itemSelected;
        private SolidColorBrush? _itemForeground;
        private SolidColorBrush? _itemSelectedForeground;
        private SolidColorBrush? _itemSecondary;
        private SolidColorBrush? _itemAccent;

        private nint _targetHwnd;
        private WindowRECT _targetRect;
        private bool _hasTargetGeometry;
        private int _bottomOffsetDip;
        private DispatcherQueueTimer? _refocusTimer;
        private bool _closed;
        private bool _lastImmersiveDark;
        private int _lastDwmBorderHr;
        private bool _commitInProgress;

        /// <summary>诊断日志：只追加，不写入用户数据目录以外的地方。</summary>
        private static readonly string DiagLogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "JunEcho",
            "superinput-diag.log");

        private static bool _diagSessionStarted;

        public SuperInputWindow(
            CommonModel.Settings.IAppSettingsService settings,
            IThemeService? themeService,
            IScriptSearchService searchService)
        {
            _themeService = themeService;
            _settings = settings;

            // 外壳宿主依赖窗口皮肤字典里的隐式样式；浮窗自己保证已挂载，
            // 不依赖 BaseWindow 先运行过（两处同一 URI，重复挂载会被去重）。
            EnsureWindowSkinResources();

            InitializeComponent();

            ConfigureWindowChrome();

            // WinUI 的默认窗口带 WS_EX_WINDOWEDGE，user32 会沿窗口外沿画一圈凸起边缘
            // （浅色下就是用户看到的那条白边）。浮层不需要任何非客户区，直接清掉。
            WindowHelper.RemoveWindowBorder(this.GetWindowHandle());

            AttachTheme();

            _viewModel = new SuperInputWindowVM(searchService, settings);
            ShellHost.DataContext = _viewModel;

            // 内层内容整体垂直居中（尺度仍由主题内边距/行高决定）。
            ShellHost.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ShellHost.VerticalContentAlignment = VerticalAlignment.Center;
            ContentGrid.VerticalAlignment = VerticalAlignment.Center;

            CandidateList.ItemsSource = _viewModel.Candidates;
            _viewModel.CandidatesChanged += OnCandidatesChanged;
            _viewModel.CommitRequested += OnCommitRequested;
            _viewModel.Warmup();

            InputBox.TextCompositionStarted += (_, _) => _viewModel.SetCompositionActive(true);
            InputBox.TextCompositionEnded += (_, _) => _viewModel.SetCompositionActive(false);

            CandidateList.SelectionChanged += OnCandidateSelectionChanged;
            CandidateList.ContainerContentChanging += OnContainerContentChanging;

            ShellHost.Loaded += OnRootLoaded;
            Closed += OnWindowClosed;
        }

        /// <summary>
        /// 吸附到新目标：只记目标句柄与偏移，几何由吸附服务推送。
        /// 同一目标只更新偏移，保留“换目标重挂”的幂等语义。
        /// </summary>
        public void AttachTarget(nint targetRootHwnd, int bottomOffsetDip)
        {
            if (_closed || targetRootHwnd == 0)
            {
                return;
            }

            _bottomOffsetDip = bottomOffsetDip;
            if (_targetHwnd == targetRootHwnd)
            {
                Reposition();
                return;
            }

            DetachTarget();
            _targetHwnd = targetRootHwnd;
            _hasTargetGeometry = false;
        }

        /// <summary>吸附服务推送的目标几何（唯一来源），浮窗不再自己监听矩形。</summary>
        public void UpdateTargetGeometry(WindowRECT targetRect)
        {
            if (_closed || _targetHwnd == 0)
            {
                return;
            }

            if (targetRect.Width <= 0 || targetRect.Height <= 0)
            {
                return;
            }

            _targetRect = targetRect;
            _hasTargetGeometry = true;

            if (AppWindow.IsVisible)
            {
                ApplyLayout(targetRect.Left, targetRect.Top, targetRect.Right, targetRect.Bottom);
            }
        }

        /// <summary>停止跟随当前目标。</summary>
        public void DetachTarget()
        {
            _targetHwnd = 0;
            _hasTargetGeometry = false;
        }

        /// <summary>显示浮窗但不抢目标窗口焦点；需要输入时由用户点击。</summary>
        public void Present()
        {
            if (_closed || _targetHwnd == 0 || !_hasTargetGeometry)
            {
                return;
            }

            if (!AppWindow.IsVisible)
            {
                AppWindow.Show(false);
            }

            // WinUI 在首次显示时可能重新带上窗口边缘样式，显示后再清一次。
            WindowHelper.RemoveWindowBorder(this.GetWindowHandle());
            _viewModel.SetPresented(true);
            Reposition();
            WriteDiagnostics("present");
        }

        /// <summary>隐藏浮窗（保留窗口，回到目标时再显示）。</summary>
        public void Dismiss()
        {
            if (_closed)
            {
                return;
            }

            if (AppWindow.IsVisible)
            {
                AppWindow.Hide();
            }

            _viewModel.SetPresented(false);
            RaiseBoundsCleared();
        }

        /// <summary>销毁浮窗：停跟随、退订事件、关闭窗口。</summary>
        public void Shutdown()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            DetachTarget();
            RaiseBoundsCleared();
            Cleanup();
            Close();
        }

        private void Cleanup()
        {
            if (_themeScope is not null)
            {
                _themeScope.Applied -= OnThemeScopeApplied;
                _themeScope.Dispose();
                _themeScope = null;
            }

            ShellHost.Loaded -= OnRootLoaded;
            CandidateList.SelectionChanged -= OnCandidateSelectionChanged;
            CandidateList.ContainerContentChanging -= OnContainerContentChanging;
            _viewModel.CandidatesChanged -= OnCandidatesChanged;
            _viewModel.CommitRequested -= OnCommitRequested;
            _viewModel.Dispose();

            _refocusTimer?.Stop();
            _refocusTimer = null;
        }

        /// <summary>
        /// 挂载窗口皮肤字典（与 BaseWindow 同一 URI）。已挂载时直接返回，可重复调用。
        /// </summary>
        private static void EnsureWindowSkinResources()
        {
            if (Application.Current?.Resources is not ResourceDictionary resources)
            {
                return;
            }

            var uri = new Uri("ms-appx:///Styles/Themes/WindowSkinStyle.xaml");
            foreach (var dictionary in resources.MergedDictionaries)
            {
                if (dictionary.Source == uri)
                {
                    return;
                }
            }

            resources.MergedDictionaries.Add(new ResourceDictionary { Source = uri });
        }

        private void ConfigureWindowChrome()
        {
            var manager = WindowManager.Get(this);
            manager.IsMinimizable = false;
            manager.IsMaximizable = false;
            manager.IsResizable = false;
            manager.IsTitleBarVisible = false;
            manager.IsAlwaysOnTop = true;

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
            }

            // 不占任务栏/Alt+Tab，并显式清掉 NOACTIVATE：浮窗必须能被点击激活并接受键盘。
            WindowHelper.MarkToolWindow(this.GetWindowHandle());
        }

        /// <summary>
        /// 浮层只吃主题引擎的浮层作用域：不读主窗口皮肤（壁纸/渐变/材质会渗进来），
        /// 主题变更由 ThemeScope 的 Applied 回调重新取值，不需要自己订阅 ThemeChanged。
        /// </summary>
        private void AttachTheme()
        {
            if (_themeService is null)
            {
                return;
            }

            _themeScope = ThemeScope.Attach(ShellHost, _themeService, ThemeOverlay.RegionKey, reapplyOnThemeChanged: true);
            _themeScope.Applied += OnThemeScopeApplied;
            ApplySurface();
        }

        private void OnThemeScopeApplied(object? sender, EventArgs e) => ApplySurface();

        /// <summary>把一次主题解析结果落到窗口：表面、输入框、候选行度量与行态颜色。</summary>
        private void ApplySurface()
        {
            if (_themeService is null)
            {
                return;
            }

            var surface = ThemeOverlay.Resolve(_themeService);
            _surface = surface;

            // 与主窗口同一套外壳：WindowBackgroundHost 边到边铺满，窗口表面全部由它绘制。
            // 内容层背景必须不透明：半透明一律交给窗口级 SetWindowOpacity，
            // 否则叠在系统浅色窗口表面上会整体发白。
            var cornerRadius = Math.Max(surface.CornerRadius, SystemWindowCornerRadiusDip);
            ShellHost.Background = ToOpaque(surface.Background);
            ShellHost.CornerRadius = new CornerRadius(cornerRadius);
            ShellHost.BorderBrush = surface.Border;
            ShellHost.BorderThickness = new Thickness(0);

            // 不把不透明度做在元素上：元素半透明会把窗口底层（浅色）透出来，正是白底的来源。
            // 与主窗口一致，改用 Win32 分层窗口的整体 alpha。
            ShellHost.Opacity = 1;

            // 主题给的内边距统一落到内容层，输入框不再自带上下不对称的 Margin。
            ContentGrid.Padding = new Thickness(surface.ContentPadding);

            var windowStyle = _themeService.ResolveWindow();
            var isDark = windowStyle.Variant switch
            {
                ThemeVariant.Dark => true,
                ThemeVariant.Light => false,
                _ => ShellHost.ActualTheme == ElementTheme.Dark
            };

            // 控件模板的默认底色跟随这里：不设的话浅色系统主题会给未显式着色的控件刷白。
            ShellHost.RequestedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;

            var hwnd = this.GetWindowHandle();
            _lastImmersiveDark = isDark;
            if (hwnd != 0)
            {
                _windowAppearance.SetWindowOpacity(hwnd, surface.Opacity);
                _windowAppearance.SetImmersiveDarkMode(hwnd, isDark);
                _windowAppearance.SetWindowCornerPreference(hwnd, cornerRadius);
                _lastDwmBorderHr = DisableDwmBorder(hwnd);
            }

            var transparent = new SolidColorBrush(Colors.Transparent);
            InputBox.Background = transparent;
            InputBox.BorderThickness = new Thickness(0);
            // 高度与内边距同源：内边距四边都取主题值，输入框自然高度 = 文本行高 + 内边距，
            // 不再用 MinHeight 撑出多余空间导致文字被模板顶到上方。
            InputBox.MinHeight = 0;
            InputBox.Padding = new Thickness(surface.ContentPadding);
            InputBox.Foreground = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.Foreground, ThemeOverlay.RegionKey);
            InputBox.PlaceholderForeground = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.PlaceholderForeground, ThemeOverlay.RegionKey);

            CandidateList.Background = transparent;
            CandidateList.BorderThickness = new Thickness(0);

            _itemBackground = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.Background, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);
            _itemHover = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.HoverBackground, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);
            _itemPressed = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.PressedBackground, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);
            _itemSelected = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.SelectedBackground, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);
            _itemForeground = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.Foreground, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);
            _itemSelectedForeground = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.SelectedForeground, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);
            _itemSecondary = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.DisabledForeground, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);
            _itemAccent = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.Accent, ThemeOverlay.RegionKey, ThemeOverlay.CandidateKey);

            _hoveredItem = null;
            _pressedItem = null;
            RefreshCandidateVisuals();
            Reposition();
            WriteDiagnostics("theme");
        }

        private void OnRootLoaded(object sender, RoutedEventArgs e)
        {
            Reposition();
            AlignPlaceholder();
        }

        /// <summary>
        /// 占位文字在模板里是独立的 ContentPresenter，且不像正文那样绑定 VerticalContentAlignment，
        /// 默认按 Stretch 铺满后内部文本顶对齐，看起来比输入文字偏上。
        /// 这里找到该模板部件并把它改成垂直居中，与正文对齐。
        /// </summary>
        private void AlignPlaceholder()
        {
            var placeholder = InputBox.PlaceholderText;
            if (string.IsNullOrEmpty(placeholder))
            {
                return;
            }

            AlignPlaceholderIn(InputBox, 0, placeholder);
        }

        private static void AlignPlaceholderIn(DependencyObject root, int depth, string placeholder)
        {
            if (depth > 4)
            {
                return;
            }

            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is ContentPresenter presenter
                    && presenter.Content is string text
                    && string.Equals(text, placeholder, StringComparison.Ordinal))
                {
                    presenter.VerticalAlignment = VerticalAlignment.Center;
                    presenter.HorizontalAlignment = HorizontalAlignment.Left;
                }

                AlignPlaceholderIn(child, depth + 1, placeholder);
            }
        }

        // ====================================================================
        // 定位
        // ====================================================================

        private void Reposition()
        {
            if (_closed || _targetHwnd == 0 || !_hasTargetGeometry)
            {
                return;
            }

            ApplyLayout(_targetRect.Left, _targetRect.Top, _targetRect.Right, _targetRect.Bottom);
        }

        /// <summary>
        /// 宽度对齐目标窗口，上沿 = 目标底边 + 底部偏移（DIP 按目标 DPI 换算）。
        /// 高度由内容（输入框 + 候选行数）决定，上沿固定，所以候选增减时输入框不跳。
        /// </summary>
        private void ApplyLayout(int left, int top, int right, int bottom)
        {
            var targetWidth = right - left;
            if (targetWidth <= 0)
            {
                return;
            }

            var dpi = GetDpiForWindow(_targetHwnd);
            var scale = dpi <= 0 ? 1d : dpi / 96d;

            ShellHost.Measure(new Size(targetWidth / scale, double.PositiveInfinity));
            var heightDip = ShellHost.DesiredSize.Height;
            if (heightDip <= 0)
            {
                return;
            }

            var widthPx = targetWidth;
            var heightPx = (int)Math.Ceiling(heightDip * scale);
            var x = left;
            var y = bottom + (int)Math.Round(_bottomOffsetDip * scale);

            var desktop = WindowHelper.GetWindowRECT(WindowHelper.GetDesktopWindowHandle());
            // GetDesktopWindow 只代表主显示器：目标在别的显示器时不夹取，避免把浮窗推回主屏。
            var onPrimary = right > desktop.Left && left < desktop.Right;
            if (desktop.Width > 0 && onPrimary)
            {
                if (y + heightPx > desktop.Bottom)
                {
                    y = Math.Max(desktop.Top, desktop.Bottom - heightPx);
                }

                if (x < desktop.Left)
                {
                    x = desktop.Left;
                }
                else if (x + widthPx > desktop.Right)
                {
                    x = Math.Max(desktop.Left, desktop.Right - widthPx);
                }

                if (y < desktop.Top)
                {
                    y = desktop.Top;
                }
            }

            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, widthPx, heightPx));

            // 外壳据此把浮窗矩形转给通知服务做避让；隐藏时推送 null。
            _bounds = new Windows.Graphics.RectInt32(x, y, widthPx, heightPx);
            BoundsChanged?.Invoke(_bounds);
        }

        private Windows.Graphics.RectInt32? _bounds;

        /// <summary>浮窗当前屏幕矩形（物理像素）；隐藏时为 null。只在 UI 线程触发。</summary>
        internal event Action<Windows.Graphics.RectInt32?>? BoundsChanged;

        private void RaiseBoundsCleared()
        {
            if (_bounds is null)
            {
                return;
            }

            _bounds = null;
            BoundsChanged?.Invoke(null);
        }

        // ====================================================================
        // 输入、候选与上屏
        // ====================================================================

        private void OnCandidatesChanged()
        {
            if (_closed)
            {
                return;
            }

            var hasCandidates = _viewModel.Candidates.Count > 0;
            CandidateList.Visibility = hasCandidates ? Visibility.Visible : Visibility.Collapsed;
            if (hasCandidates)
            {
                CandidateList.SelectedIndex = 0;
            }

            // 集合刚被替换时，ListView 还没有生成/重绑容器，行文本要等 ContainerContentChanging 才更新。
            // 这里显式跑一次同步布局（UpdateLayout 等价于 InvalidateMeasure + InvalidateArrange），
            // 让容器在本帧内完成生成与重绑，而不是等下一次输入事件才推着渲染管线走。
            ShellHost.UpdateLayout();

            RefreshCandidateVisuals();
            Reposition();

            // 窗口高度已按新候选重算，再排一次，让新尺寸下的内容参与同一帧呈现。
            ShellHost.UpdateLayout();

            LogLine(
                $"candidates applied={_viewModel.Candidates.Count} list.items={CandidateList.Items.Count} " +
                $"list.actual={CandidateList.ActualWidth:0.##}x{CandidateList.ActualHeight:0.##} " +
                $"list.desired={CandidateList.DesiredSize.Width:0.##}x{CandidateList.DesiredSize.Height:0.##} " +
                $"list.vis={CandidateList.Visibility} shell.desired={ShellHost.DesiredSize.Height:0.##} " +
                $"win.client={AppWindow.ClientSize.Width}x{AppWindow.ClientSize.Height} " +
                $"thread={Environment.CurrentManagedThreadId} hasUiAccess={DispatcherQueue.HasThreadAccess}");
        }

        private void OnCandidateSelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshCandidateVisuals();

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                if (ReferenceEquals(args.ItemContainer, _hoveredItem)) _hoveredItem = null;
                if (ReferenceEquals(args.ItemContainer, _pressedItem)) _pressedItem = null;
                return;
            }

            if (args.ItemContainer is not ListViewItem item)
            {
                return;
            }

            if (_wiredItems.Add(item))
            {
                item.PointerEntered += OnItemPointerEntered;
                item.PointerExited += OnItemPointerExited;
                item.PointerPressed += OnItemPointerPressed;
                item.PointerReleased += OnItemPointerReleased;
                item.PointerCanceled += OnItemPointerReleased;
                item.PointerCaptureLost += OnItemPointerReleased;
            }

            if (_surface is { } surface)
            {
                item.MinHeight = surface.ItemHeight;
                item.Padding = new Thickness(surface.ContentPadding);
            }

            ApplyItemVisual(item);
        }

        private void RefreshCandidateVisuals()
        {
            for (var i = 0; i < CandidateList.Items.Count; i++)
            {
                if (CandidateList.ContainerFromIndex(i) is ListViewItem item)
                {
                    ApplyItemVisual(item);
                }
            }
        }

        /// <summary>行态颜色全部来自 ThemeBrushes 的槽位解析，不使用系统默认的悬停/选中资源。</summary>
        private void ApplyItemVisual(ListViewItem item)
        {
            var selected = ReferenceEquals(CandidateList.SelectedItem, item.Content);
            var background = selected && _itemSelected is not null
                ? _itemSelected
                : ReferenceEquals(item, _pressedItem) && _itemPressed is not null
                    ? _itemPressed
                    : ReferenceEquals(item, _hoveredItem) && _itemHover is not null
                        ? _itemHover
                        : _itemBackground;

            item.Background = background;
            item.Foreground = selected && _itemSelectedForeground is not null
                ? _itemSelectedForeground
                : _itemForeground;

            if (item.ContentTemplateRoot is Grid grid)
            {
                if (grid.Children.Count > 0 && grid.Children[0] is TextBlock text)
                {
                    text.Foreground = item.Foreground;
                    ApplyCandidateText(text, item.Content as SuperInputCandidate);
                }

                if (grid.Children.Count > 1 && grid.Children[1] is TextBlock source)
                {
                    source.Foreground = _itemSecondary ?? item.Foreground;
                }
            }
        }

        /// <summary>按检索结果给出的 MatchedIndices 高亮，不在外壳里复刻匹配逻辑。</summary>
        private void ApplyCandidateText(TextBlock target, SuperInputCandidate? candidate)
        {
            target.Inlines.Clear();
            if (candidate is null || string.IsNullOrEmpty(candidate.Text))
            {
                return;
            }

            var text = candidate.Text;
            var indices = candidate.MatchedIndices;
            if (indices is null || indices.Count == 0 || _itemAccent is null)
            {
                target.Inlines.Add(new Run { Text = text });
                return;
            }

            var matched = new HashSet<int>(indices);
            var start = 0;
            var currentMatched = matched.Contains(0);
            for (var i = 1; i <= text.Length; i++)
            {
                var isMatched = i < text.Length && matched.Contains(i);
                if (i != text.Length && isMatched == currentMatched)
                {
                    continue;
                }

                var run = new Run { Text = text.Substring(start, i - start) };
                if (currentMatched)
                {
                    run.Foreground = _itemAccent;
                    run.FontWeight = FontWeights.SemiBold;
                }

                target.Inlines.Add(run);
                start = i;
                currentMatched = isMatched;
            }
        }

        private void OnItemPointerEntered(object sender, PointerRoutedEventArgs e)
        {
            if (sender is not ListViewItem item)
            {
                return;
            }

            _hoveredItem = item;
            ApplyItemVisual(item);
        }

        private void OnItemPointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (sender is not ListViewItem item)
            {
                return;
            }

            if (ReferenceEquals(_hoveredItem, item))
            {
                _hoveredItem = null;
            }

            ApplyItemVisual(item);
        }

        private void OnItemPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (sender is not ListViewItem item)
            {
                return;
            }

            _pressedItem = item;
            ApplyItemVisual(item);
        }

        private void OnItemPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (sender is not ListViewItem item)
            {
                return;
            }

            if (ReferenceEquals(_pressedItem, item))
            {
                _pressedItem = null;
            }

            ApplyItemVisual(item);
        }

        /// <summary>
        /// 逐字驱动检索：WinUI 的 TextBox.Text 绑定不保证按键即回写源（也没有 WPF 的
        /// UpdateSourceTrigger），所以用 TextChanged 显式把文本推给 VM。
        /// </summary>
        private void OnInputTextChanged(object sender, TextChangedEventArgs e)
        {
            if (InputBox.Text != _viewModel.Query)
            {
                _viewModel.Query = InputBox.Text;
            }
        }

        private void OnInputPreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (_closed)
            {
                return;
            }

            switch (e.Key)
            {
                case VirtualKey.Down:
                    MoveSelection(1);
                    e.Handled = true;
                    break;

                case VirtualKey.Up:
                    MoveSelection(-1);
                    e.Handled = true;
                    break;

                case VirtualKey.Enter:
                    if (CommitSelection())
                    {
                        e.Handled = true;
                    }
                    break;
            }
        }

        private void MoveSelection(int delta)
        {
            var count = CandidateList.Items.Count;
            if (count == 0)
            {
                return;
            }

            var index = Math.Clamp(CandidateList.SelectedIndex + delta, 0, count - 1);
            CandidateList.SelectedIndex = index;
            CandidateList.ScrollIntoView(CandidateList.Items[index]);
        }

        private bool CommitSelection()
        {
            if (CandidateList.SelectedItem is SuperInputCandidate candidate)
            {
                _viewModel.Commit(candidate);
                return true;
            }

            return false;
        }

        private void OnCandidateItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is SuperInputCandidate candidate)
            {
                _viewModel.Commit(candidate);
            }
        }

        private void OnCommitRequested(string text)
        {
            // 候选点击与键盘提交都汇到这一处；重入守卫保证一次提交只走一遍。
            if (_commitInProgress)
            {
                return;
            }

            var target = _targetHwnd;
            if (target == 0 || string.IsNullOrEmpty(text))
            {
                return;
            }

            // 目标窗口已不存在时视为上屏失败：保留输入，便于用户重试或改选。
            var targetRect = WindowHelper.GetWindowRECT(target);
            if (targetRect.Width <= 0 || targetRect.Height <= 0)
            {
                return;
            }

            _commitInProgress = true;
            try
            {
                try
                {
                    // Win32 上屏：先把目标窗口拉回前台，再以 Unicode 按键把文本打进它的输入焦点。
                    WindowHelper.SendText(target, text, appendEnter: false);
                }
                catch
                {
                    // 上屏失败不清空输入。
                    return;
                }

                // 只有上屏成功且开关打开时才补一次回车；开关运行时读取，不缓存。
                if (_settings.SuperInputAutoSend)
                {
                    try
                    {
                        // 沿用同一发送通道（SendInput），只是这次只追加回车键。
                        WindowHelper.SendText(target, string.Empty, appendEnter: true);
                    }
                    catch (Exception ex)
                    {
                        // 回车失败按失败处理：保留输入，并留下可查记录。
                        LogLine($"commit.enterSend=failed target=0x{target:X} error={ex.GetType().Name}:{ex.Message}");
                        return;
                    }
                }

                // 上屏后浮窗不关闭：清空输入与候选，稍后把焦点交还浮窗输入框。
                _viewModel.Reset();
                ScheduleRefocus();
            }
            finally
            {
                _commitInProgress = false;
            }
        }

        /// <summary>向诊断文件追加一行（只追加，异常吞掉）。</summary>
        private static void LogLine(string line)
        {
            try
            {
                var directory = Path.GetDirectoryName(DiagLogPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.AppendAllText(DiagLogPath, $"--- {DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}", Encoding.UTF8);
            }
            catch
            {
            }
        }

        private void ScheduleRefocus()
        {
            if (_closed)
            {
                return;
            }

            if (_refocusTimer is null)
            {
                _refocusTimer = DispatcherQueue.CreateTimer();
                _refocusTimer.Interval = TimeSpan.FromMilliseconds(RefocusDelayMs);
                _refocusTimer.IsRepeating = false;
                _refocusTimer.Tick += OnRefocusTick;
            }

            _refocusTimer.Stop();
            _refocusTimer.Start();
        }

        private void OnRefocusTick(DispatcherQueueTimer sender, object args)
        {
            if (_closed)
            {
                return;
            }

            Activate();
            var hwnd = this.GetWindowHandle();
            if (hwnd != 0)
            {
                SetForegroundWindow(hwnd);
            }

            InputBox.Focus(FocusState.Programmatic);
        }

        private void OnWindowClosed(object sender, WindowEventArgs args)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            DetachTarget();
            Cleanup();
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(nint hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(nint hWnd);

        private const int DwmwaBorderColor = 34;
        private const uint DwmColorNone = 0xFFFFFFFE;

        /// <summary>Win11 系统圆角半径（DIP）。内容圆角以此为下限，避免四角露出窗口底层。</summary>
        private const double SystemWindowCornerRadiusDip = 8;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(nint hWnd, int attribute, ref uint value, int size);

        /// <summary>
        /// 固定去掉 DWM 的 1px 系统描边。系统会按当前明暗主题给它上色（浅色主题下就是白边），
        /// 且不受主题边框色控制；需要描边时由内容层用主题色画。
        /// </summary>
        private static int DisableDwmBorder(nint hwnd)
        {
            var value = DwmColorNone;
            return DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref value, sizeof(uint));
        }

        // ====================================================================
        // 诊断
        // ====================================================================

        /// <summary>把背景强制成不透明：透明度只由窗口级 alpha 承担。</summary>
        private static SolidColorBrush ToOpaque(SolidColorBrush brush)
        {
            var color = brush.Color;
            if (color.A == 255)
            {
                return brush;
            }

            return new SolidColorBrush(Color.FromArgb(255, color.R, color.G, color.B));
        }

        private static string Hex(Color color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

        /// <summary>
        /// 追加一次结构化诊断。所有异常都吞掉：日志不能影响显示。
        /// </summary>
        private void WriteDiagnostics(string phase)
        {
            try
            {
                var directory = Path.GetDirectoryName(DiagLogPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var sb = new StringBuilder();
                if (!_diagSessionStarted)
                {
                    _diagSessionStarted = true;
                    sb.AppendLine($"===== session={DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} pid={Environment.ProcessId} =====");
                }

                sb.AppendLine($"--- phase={phase} at={DateTime.Now:HH:mm:ss.fff} ---");
                sb.AppendLine($"app.requestedTheme={Application.Current?.RequestedTheme}");
                sb.AppendLine($"window.requestedTheme={ShellHost.RequestedTheme}");
                sb.AppendLine($"window.actualTheme={ShellHost.ActualTheme}");
                sb.AppendLine($"dwm.immersiveDark={_lastImmersiveDark}");

                if (_surface is { } surface)
                {
                    sb.AppendLine($"overlay.background={Hex(surface.Background.Color)}");
                    sb.AppendLine($"overlay.border={Hex(surface.Border.Color)}");
                    sb.AppendLine($"overlay.cornerRadius={surface.CornerRadius}");
                    sb.AppendLine($"overlay.opacity={surface.Opacity}");
                    sb.AppendLine($"overlay.itemHeight={surface.ItemHeight}");
                    sb.AppendLine($"overlay.contentPadding={surface.ContentPadding}");
                }

                if (_themeService is not null)
                {
                    var profile = _themeService.ActiveProfile;
                    sb.AppendLine($"skin.id={profile?.Id}");
                    sb.AppendLine($"skin.name={profile?.Name}");
                    sb.AppendLine($"skin.variant={profile?.Variant}");
                    sb.AppendLine($"window.variant={_themeService.ResolveWindow().Variant}");
                }

                AppendVisualTree(sb, ShellHost, 0, 6);
                AppendWindowState(sb);
                sb.AppendLine();

                File.AppendAllText(DiagLogPath, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }

        private static void AppendVisualTree(StringBuilder sb, DependencyObject root, int depth, int maxDepth)
        {
            var indent = new string(' ', depth * 2);
            if (root is FrameworkElement element)
            {
                sb.AppendLine(
                    $"{indent}element={root.GetType().Name} bg={DescribeBackground(root)} " +
                    $"border={DescribeBorderThickness(root)} opacity={element.Opacity:0.##} " +
                    $"size={element.ActualWidth:0.##}x{element.ActualHeight:0.##} " +
                    $"desired={element.DesiredSize.Width:0.##}x{element.DesiredSize.Height:0.##} " +
                    $"va={element.VerticalAlignment} hva={element.HorizontalAlignment} " +
                    $"vca={(element as Control)?.VerticalContentAlignment.ToString() ?? "n/a"} " +
                    $"margin={element.Margin} " +
                    $"visibility={element.Visibility}");
            }

            if (depth >= maxDepth)
            {
                return;
            }

            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                AppendVisualTree(sb, VisualTreeHelper.GetChild(root, i), depth + 1, maxDepth);
            }
        }

        private static string DescribeBackground(DependencyObject obj)
        {
            Brush? brush = obj switch
            {
                Panel panel => panel.Background,
                Control control => control.Background,
                Border border => border.Background,
                _ => null
            };

            return brush switch
            {
                null => "null",
                SolidColorBrush solid => $"SolidColorBrush{Hex(solid.Color)}",
                _ => brush.GetType().Name
            };
        }

        private static string DescribeBorderThickness(DependencyObject obj) => obj switch
        {
            Control control => control.BorderThickness.ToString(),
            Border border => border.BorderThickness.ToString(),
            Grid grid => grid.BorderThickness.ToString(),
            _ => "-"
        };

        private void AppendWindowState(StringBuilder sb)
        {
            var hwnd = this.GetWindowHandle();
            if (hwnd == 0)
            {
                sb.AppendLine("win.hwnd=0");
                return;
            }

            var ex = (long)GetWindowLongPtr(hwnd, GwlExStyle);
            var style = (long)GetWindowLongPtr(hwnd, GwlStyle);
            sb.AppendLine($"win.hwnd=0x{hwnd:X}");
            sb.AppendLine($"win.style=0x{style:X8}");
            sb.AppendLine($"win.caption={(style & 0x00C00000L) != 0}");
            sb.AppendLine($"win.thickframe={(style & 0x00040000L) != 0}");
            sb.AppendLine($"win.border={(style & 0x00800000L) != 0}");
            sb.AppendLine($"win.dlgframe={(style & 0x00400000L) != 0}");
            sb.AppendLine($"win.exstyle=0x{ex:X8}");
            sb.AppendLine($"win.windowedEdge={(ex & 0x00000100L) != 0}");
            sb.AppendLine($"win.layered={(ex & 0x00080000L) != 0}");
            sb.AppendLine($"win.noactivate={(ex & 0x08000000L) != 0}");
            sb.AppendLine($"win.toolwindow={(ex & 0x00000080L) != 0}");
            sb.AppendLine($"win.topmost={(ex & 0x00000008L) != 0}");
            sb.AppendLine($"win.appwindow={(ex & 0x00040000L) != 0}");
            sb.AppendLine($"dwm.setBorder.hr=0x{_lastDwmBorderHr:X8}");

            var corner = 0;
            var cornerHr = DwmGetWindowAttribute(hwnd, DwmwaWindowCornerPreference, out corner, sizeof(int));
            sb.AppendLine($"dwm.cornerPreference={(cornerHr == 0 ? corner : -1)}");

            var borderColor = 0;
            var borderHr = DwmGetWindowAttribute(hwnd, DwmwaBorderColor, out borderColor, sizeof(int));
            sb.AppendLine($"dwm.borderColor={(borderHr == 0 ? $"0x{borderColor:X8}" : "n/a")}");
        }

        private const int GwlExStyle = -20;
        private const int GwlStyle = -16;
        private const int DwmwaWindowCornerPreference = 33;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern nint GetWindowLongPtr(nint hWnd, int index);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(nint hWnd, int attribute, out int value, int size);
    }
}
