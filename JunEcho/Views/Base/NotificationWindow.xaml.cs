using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

using CommonModel.Theming;

using JunEcho.Services;
using JunEcho.Services.Impl;
using JunEcho.Theming;

using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using Windows.Graphics;
using Windows.UI;

using Win32Library.Window;

using WinUIEx;

namespace JunEcho.Views.Base
{
    /// <summary>
    /// 统一通知窗口：常驻复用，全部收起后隐藏而不销毁。
    /// 只承担呈现与摆放，队列、计时、去重全部由 <see cref="NotificationQueue"/> 决定。
    /// </summary>
    public sealed partial class NotificationWindow : Window
    {
        // 尺寸全部来自 NotificationMetrics，这里只做别名，避免多处散落字面量。
        private const double WidthDip = NotificationMetrics.Width;
        private const double MarginDip = NotificationMetrics.Margin;
        private const double SpacingDip = NotificationMetrics.Spacing;
        private const double MinCornerRadiusDip = 8;
        private const int DwmwaBorderColor = 34;
        private const uint DwmwaColorNone = 0xFFFFFFFE;

        private readonly Action<long> _dismiss;
        private readonly Action<bool> _hover;
        private readonly IThemeService? _themeService;
        private readonly IWindowAppearanceApplier _windowAppearance = new WindowAppearanceHelper();
        private readonly NoticeAnchor _anchor = NoticeAnchor.BottomCenter;
        private readonly List<NoticeRect> _exclusions = new();

        private ThemeScopeHost? _scope;
        private IReadOnlyList<NoticeItem> _lastItems = Array.Empty<NoticeItem>();
        private double _cornerRadius = MinCornerRadiusDip;
        private double _contentPadding = NotificationMetrics.ContentPadding;
        private double _itemHeight = NotificationMetrics.ItemHeight;
        private Brush _foreground = new SolidColorBrush(Colors.White);
        private Brush _secondaryForeground = new SolidColorBrush(Colors.White);
        private readonly Dictionary<NoticeLevel, Brush> _levelBrushes = new();
        private bool _closed;

        internal NotificationWindow(Action<long> dismiss, Action<bool> hover, IThemeService? themeService)
        {
            _dismiss = dismiss;
            _hover = hover;
            _themeService = themeService;

            InitializeComponent();

            // 复用项目既有的不可选中封装：NOACTIVATE + TOOLWINDOW + TOPMOST。
            // 鼠标点击仍会送达本窗口，所以关闭按钮可点，只是不会激活窗口。
            WindowHelper.NoActivateWindow(this.GetWindowHandle());
            WindowHelper.RemoveWindowBorder(this.GetWindowHandle());

            // 内部内容垂直居中；具体尺度仍由主题内边距/行高驱动。
            ShellHost.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ShellHost.VerticalContentAlignment = VerticalAlignment.Center;

            ShellHost.PointerEntered += (_, _) => _hover(true);
            ShellHost.PointerExited += (_, _) => _hover(false);
            Closed += OnWindowClosed;

            if (_themeService is not null)
            {
                _scope = ThemeScope.Attach(ShellHost, _themeService, ThemeKeys.RegionNotification, reapplyOnThemeChanged: true);
                if (_scope is not null)
                {
                    _scope.Applied += (_, _) =>
                    {
                        ApplySurface();
                        Render(_lastItems);
                    };
                }

                _scope?.ApplyNow();
            }

            ApplySurface();
        }

        /// <summary>外部排除区（DIP）：例如超级输入浮窗矩形。相交则整体避让。</summary>
        internal void SetExclusions(IReadOnlyList<NoticeRect>? exclusions)
        {
            _exclusions.Clear();
            if (exclusions is not null)
            {
                _exclusions.AddRange(exclusions);
            }

            Render(_lastItems);
        }

        /// <summary>按给定顺序渲染；顺序即队列序号顺序，已有条目位置不变。</summary>
        internal void Render(IReadOnlyList<NoticeItem> items)
        {
            _lastItems = items;

            if (items.Count == 0)
            {
                AppWindow.Hide();
                return;
            }

            Surface.Children.Clear();

            var hwnd = this.GetWindowHandle();
            var scale = hwnd == 0 ? 1d : GetDpiForWindow(hwnd) / 96d;
            if (scale <= 0)
            {
                scale = 1d;
            }

            var area = DisplayArea.Primary.WorkArea;
            var workArea = NoticeRect.FromBounds(
                area.X / scale,
                area.Y / scale,
                (area.X + area.Width) / scale,
                (area.Y + area.Height) / scale);

            // 宽度与布局函数用同一来源：固定宽度，越界时夹进工作区并保留外边距。
            var width = Math.Min(WidthDip, Math.Max(0, workArea.Width - MarginDip * 2));

            var heights = new List<double>(items.Count);
            var cards = new List<Border>(items.Count);

            foreach (var item in items)
            {
                var card = CreateCard(item);
                card.Width = width;
                card.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
                heights.Add(card.DesiredSize.Height);
                cards.Add(card);
                Surface.Children.Add(card);
            }

            var rects = NoticeLayout.Compute(_anchor, workArea, heights, SpacingDip, MarginDip, WidthDip, _exclusions);
            if (rects.Count != cards.Count)
            {
                return;
            }

            var union = NoticeLayout.Union(rects);

            // 画布与窗口同尺寸；卡片显式铺满自己的矩形，不留"窗口比内容大一圈"的余地。
            Surface.Width = union.Width;
            Surface.Height = union.Height;

            for (var i = 0; i < cards.Count; i++)
            {
                cards[i].Width = rects[i].Width;
                cards[i].Height = rects[i].Height;
                Canvas.SetLeft(cards[i], rects[i].X - union.X);
                Canvas.SetTop(cards[i], rects[i].Y - union.Y);
            }

            // 先量后摆：整块一次性定位，避免逐条移动造成的跳动。
            AppWindow.MoveAndResize(new RectInt32(
                (int)Math.Round(union.X * scale),
                (int)Math.Round(union.Y * scale),
                Math.Max(1, (int)Math.Round(union.Width * scale)),
                Math.Max(1, (int)Math.Round(union.Height * scale))));

            if (!AppWindow.IsVisible)
            {
                AppWindow.Show(false);
                // WinUI 首次显示可能把非客户区样式加回来，这里再清一次。
                WindowHelper.NoActivateWindow(this.GetWindowHandle());
                WindowHelper.RemoveWindowBorder(this.GetWindowHandle());
            }

            // 让布局先跑完，日志里的 actual 才是真实值而不是 0。
            Surface.UpdateLayout();
            LogLayout(items.Count, cards, rects, union, scale);
        }

        private const string DiagLogPath = @"%LocalAppData%\JunEcho\superinput-diag.log";

        /// <summary>把窗口/外壳/每张卡的实际尺寸与对齐方式追加到诊断日志，供判定居中问题。</summary>
        private void LogLayout(int count, List<Border> cards, IReadOnlyList<NoticeRect> rects, NoticeRect union, double scale)
        {
            try
            {
                var path = Environment.ExpandEnvironmentVariables(DiagLogPath);
                var directory = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    System.IO.Directory.CreateDirectory(directory);
                }

                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"--- phase=notification.render at={DateTime.Now:HH:mm:ss.fff} count={count} ---");
                sb.AppendLine($"win.client={AppWindow.ClientSize.Width}x{AppWindow.ClientSize.Height} scale={scale:0.###}");
                sb.AppendLine(
                    $"shell.actual={ShellHost.ActualWidth:0.##}x{ShellHost.ActualHeight:0.##} " +
                    $"shell.desired={ShellHost.DesiredSize.Width:0.##}x{ShellHost.DesiredSize.Height:0.##} " +
                    $"shell.vca={ShellHost.VerticalContentAlignment} shell.va={ShellHost.VerticalAlignment} " +
                    $"shell.padding={ShellHost.Padding}");
                sb.AppendLine($"canvas.actual={Surface.ActualWidth:0.##}x{Surface.ActualHeight:0.##} union={union.X:0.##},{union.Y:0.##},{union.Width:0.##},{union.Height:0.##}");

                for (var i = 0; i < cards.Count; i++)
                {
                    var card = cards[i];
                    var rect = rects[i];
                    sb.AppendLine(
                        $"  card[{i}] actual={card.ActualWidth:0.##}x{card.ActualHeight:0.##} " +
                        $"desired={card.DesiredSize.Width:0.##}x{card.DesiredSize.Height:0.##} " +
                        $"minHeight={card.MinHeight:0.##} padding={card.Padding} va={card.VerticalAlignment} " +
                        $"rect={rect.X:0.##},{rect.Y:0.##},{rect.Width:0.##},{rect.Height:0.##}");

                    if (card.Child is FrameworkElement child)
                    {
                        sb.AppendLine(
                            $"    content={child.GetType().Name} actual={child.ActualWidth:0.##}x{child.ActualHeight:0.##} " +
                            $"desired={child.DesiredSize.Width:0.##}x{child.DesiredSize.Height:0.##} va={child.VerticalAlignment}");
                    }
                }

                sb.AppendLine();
                System.IO.File.AppendAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
            }
            catch
            {
            }
        }

        private void ApplySurface()
        {
            if (_themeService is null)
            {
                // 没有主题服务时也要有不透明的窗口底层，否则卡片之外会露出系统默认表面（一圈空区）。
                ShellHost.Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x1F, 0x1F, 0x1F));
                ShellHost.BorderThickness = new Thickness(0);
                ShellHost.CornerRadius = new CornerRadius(_cornerRadius);
                ShellHost.Opacity = 1;
                return;
            }

            var surface = _themeService.Resolve(ThemeKeys.RegionNotification);
            var background = ThemeBrushes.CreateBrush(surface.GetColor(ThemeColorSlot.Background))
                ?? new SolidColorBrush(Color.FromArgb(0xFF, 0x1F, 0x1F, 0x1F));
            var border = ThemeBrushes.CreateBrush(surface.GetColor(ThemeColorSlot.Border))
                ?? new SolidColorBrush(Colors.Transparent);
            _foreground = ThemeBrushes.CreateBrush(surface.GetColor(ThemeColorSlot.Foreground))
                ?? new SolidColorBrush(Colors.White);
            _secondaryForeground = ThemeBrushes.CreateBrush(surface.GetColor(ThemeColorSlot.PlaceholderForeground))
                ?? _foreground;

            // 各条文字语义色与级别强调色都来自主题实例键，代码里不出现红黄绿字面量。
            _levelBrushes.Clear();
            foreach (var level in new[] { NoticeLevel.Info, NoticeLevel.Success, NoticeLevel.Warning, NoticeLevel.Error })
            {
                var key = "control.notification." + level.ToString().ToLowerInvariant();
                var accent = ThemeBrushes.Resolve(_themeService, ThemeColorSlot.Icon, ThemeKeys.RegionNotification, key)
                    ?? ThemeBrushes.Resolve(_themeService, ThemeColorSlot.Accent, ThemeKeys.RegionNotification)
                    ?? _foreground;
                _levelBrushes[level] = accent;

                var metrics = _themeService.Resolve(ThemeKeys.RegionNotification, key);
                _itemHeight = metrics.ItemHeight?.Value ?? _itemHeight;
                _contentPadding = metrics.ContentPadding?.Value ?? _contentPadding;
            }

            _cornerRadius = Math.Max(surface.CornerRadius?.Value ?? MinCornerRadiusDip, MinCornerRadiusDip);

            // 内容层必须不透明：透明/半透明交给窗口级 alpha，否则会透出系统浅色窗口表面。
            ShellHost.Background = ToOpaque(background);
            ShellHost.BorderBrush = border;
            ShellHost.BorderThickness = new Thickness(0);
            ShellHost.CornerRadius = new CornerRadius(_cornerRadius);
            ShellHost.Opacity = 1;

            var windowStyle = _themeService.ResolveWindow();
            var isDark = windowStyle.Variant switch
            {
                ThemeVariant.Dark => true,
                ThemeVariant.Light => false,
                _ => ShellHost.ActualTheme == ElementTheme.Dark
            };

            ShellHost.RequestedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;

            var hwnd = this.GetWindowHandle();
            if (hwnd != 0)
            {
                _windowAppearance.SetWindowOpacity(hwnd, Math.Clamp(surface.Opacity?.Value ?? 1, 0, 1));
                _windowAppearance.SetImmersiveDarkMode(hwnd, isDark);
                _windowAppearance.SetWindowCornerPreference(hwnd, _cornerRadius);
                DisableDwmBorder(hwnd);
            }
        }

        private Border CreateCard(NoticeItem item)
        {
            var accent = _levelBrushes.TryGetValue(item.Level, out var brush) ? brush : _foreground;

            var card = new Border
            {
                Background = ShellHost.Background,
                CornerRadius = new CornerRadius(_cornerRadius),
                Padding = new Thickness(_contentPadding),
                MinHeight = _itemHeight
            };

            var grid = new Grid { ColumnSpacing = NotificationMetrics.ContentColumnSpacing };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var bar = new Border
            {
                Width = NotificationMetrics.AccentBarWidth,
                CornerRadius = new CornerRadius(NotificationMetrics.AccentBarWidth / 2),
                Background = accent
            };
            Grid.SetColumn(bar, 0);

            var glyph = new TextBlock
            {
                Text = GlyphFor(item.Level),
                FontFamily = new FontFamily("Segoe Fluent Icons"),
                FontSize = NotificationMetrics.GlyphFontSize,
                Foreground = accent,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(glyph, 1);

            var text = new StackPanel
            {
                Spacing = NotificationMetrics.InnerSpacing,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            if (!string.IsNullOrWhiteSpace(item.Title))
            {
                text.Children.Add(new TextBlock
                {
                    Text = item.Title,
                    FontSize = NotificationMetrics.FontSize,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = _foreground
                });
            }

            text.Children.Add(new TextBlock
            {
                Text = BuildMessage(item),
                FontSize = NotificationMetrics.FontSize,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = _foreground
            });
            Grid.SetColumn(text, 2);

            var close = new Button
            {
                Content = new TextBlock
                {
                    Text = "\uE711",
                    FontFamily = new FontFamily("Segoe Fluent Icons"),
                    FontSize = NotificationMetrics.CloseGlyphFontSize,
                    Foreground = _secondaryForeground
                },
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Width = NotificationMetrics.CloseButtonSize,
                Height = NotificationMetrics.CloseButtonSize,
                VerticalAlignment = VerticalAlignment.Center
            };
            ToolTipService.SetToolTip(close, "关闭");
            close.Click += (_, _) => _dismiss(item.Id);
            Grid.SetColumn(close, 3);

            grid.Children.Add(bar);
            grid.Children.Add(glyph);
            grid.Children.Add(text);
            grid.Children.Add(close);

            card.Child = grid;
            return card;
        }

        private static string BuildMessage(NoticeItem item)
        {
            if (item.IsAggregate)
            {
                return $"还有 {item.AggregateCount} 条错误";
            }

            return item.RepeatCount > 1 ? $"{item.Message}  ×{item.RepeatCount}" : item.Message;
        }

        private static string GlyphFor(NoticeLevel level)
        {
            return level switch
            {
                NoticeLevel.Success => "\uE73E",
                NoticeLevel.Warning => "\uE7BA",
                NoticeLevel.Error => "\uEA39",
                _ => "\uE946"
            };
        }

        private static SolidColorBrush ToOpaque(SolidColorBrush brush)
        {
            var color = brush.Color;
            return new SolidColorBrush(Color.FromArgb(0xFF, color.R, color.G, color.B));
        }

        private static void DisableDwmBorder(IntPtr hwnd)
        {
            try
            {
                var value = DwmwaColorNone;
                DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref value, sizeof(uint));
            }
            catch
            {
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref uint value, int size);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        private void OnWindowClosed(object sender, WindowEventArgs args)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            _scope?.Dispose();
            _scope = null;
        }
    }
}
