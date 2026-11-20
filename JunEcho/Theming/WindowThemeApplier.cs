using System;
using System.IO;
using System.Linq;

using CommonModel.Theming;

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

using Windows.UI;

namespace JunEcho.Theming
{
    /// <summary>
    /// 窗口层主题应用：背景格式、背景图/渐变、圆角与整体不透明度。
    /// 纯 Win32 的 DWM/层窗口细节由窗口外观会话实现，这里只做 WinUI 侧内容宿主。
    /// </summary>
    public static class WindowThemeApplier
    {
        /// <summary>把窗口层样式应用到窗口内容根。</summary>
        public static void Apply(Window window, ResolvedWindowStyle style)
        {
            if (window?.Content is not FrameworkElement root)
            {
                return;
            }

            // 窗口整体不透明度由 Win32 外壳统一负责，这里不再设置内容根 Opacity，避免叠乘。
            switch (style.Surface)
            {
                case ThemeSurfaceKind.Transparent:
                    window.SystemBackdrop = null;
                    SetSurface(root, new SolidColorBrush(Colors.Transparent));
                    break;

                case ThemeSurfaceKind.SolidColor:
                    window.SystemBackdrop = null;
                    SetSurface(root, ThemeBrushes.CreateBrush(style.BackgroundColor)
                        ?? new SolidColorBrush(Colors.Transparent));
                    break;

                case ThemeSurfaceKind.Gradient:
                    window.SystemBackdrop = null;
                    SetSurface(root, (Brush?)CreateGradientBrush(style.Gradient)
                        ?? new SolidColorBrush(Colors.Transparent));
                    break;

                case ThemeSurfaceKind.Image:
                    window.SystemBackdrop = null;
                    SetSurface(root, (Brush?)CreateImageBrush(style)
                        ?? new SolidColorBrush(Colors.Transparent));
                    break;

                case ThemeSurfaceKind.Mica:
                    window.SystemBackdrop = new MicaBackdrop();
                    SetSurface(root, ThemeBrushes.CreateBrush(style.BackgroundColor));
                    break;

                case ThemeSurfaceKind.Acrylic:
                default:
                    window.SystemBackdrop = new DesktopAcrylicBackdrop();
                    SetSurface(root, ThemeBrushes.CreateBrush(style.BackgroundColor));
                    break;
            }

            if (root is Microsoft.UI.Xaml.Controls.Border border)
            {
                border.CornerRadius = new CornerRadius(style.CornerRadius);
            }
        }

        /// <summary>窗口内容根可能是 Grid/Border/Control，需要分别设置背景。</summary>
        private static void SetSurface(FrameworkElement root, Brush? brush)
        {
            switch (root)
            {
                case Microsoft.UI.Xaml.Controls.Panel panel:
                    panel.Background = brush;
                    break;
                case Microsoft.UI.Xaml.Controls.Border border:
                    border.Background = brush;
                    break;
                case Microsoft.UI.Xaml.Controls.Control control:
                    control.Background = brush;
                    break;
            }
        }

        private static LinearGradientBrush? CreateGradientBrush(ThemeGradient? gradient)
        {
            if (gradient is null || gradient.Stops.Count == 0)
            {
                return null;
            }

            var brush = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0, 0),
                EndPoint = new Windows.Foundation.Point(1, 1)
            };

            var radians = gradient.Angle * Math.PI / 180d;
            brush.StartPoint = new Windows.Foundation.Point(0.5 - Math.Cos(radians) / 2, 0.5 - Math.Sin(radians) / 2);
            brush.EndPoint = new Windows.Foundation.Point(0.5 + Math.Cos(radians) / 2, 0.5 + Math.Sin(radians) / 2);

            foreach (var stop in gradient.Stops.OrderBy(s => s.Offset))
            {
                var color = ThemeBrushes.ToColor(stop.Color);
                if (color is null)
                {
                    continue;
                }
                brush.GradientStops.Add(new GradientStop
                {
                    Color = color.Value,
                    Offset = Math.Clamp(stop.Offset, 0d, 1d)
                });
            }

            return brush;
        }

        private static ImageBrush? CreateImageBrush(ResolvedWindowStyle style)
        {
            if (string.IsNullOrWhiteSpace(style.ImagePath) || !File.Exists(style.ImagePath))
            {
                return null;
            }

            try
            {
                var image = new BitmapImage(new Uri(Path.GetFullPath(style.ImagePath)));
                return new ImageBrush
                {
                    ImageSource = image,
                    Opacity = style.ImageOpacity,
                    Stretch = Stretch.UniformToFill
                };
            }
            catch (Exception ex) when (ex is UriFormatException or IOException)
            {
                return null;
            }
        }
    }
}
