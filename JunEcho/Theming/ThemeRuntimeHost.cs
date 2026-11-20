using System;

using CommonModel.Theming;

using Microsoft.UI.Xaml;

namespace JunEcho.Theming
{
    /// <summary>
    /// 把主题引擎连接到窗口：订阅变更并应用到窗口背景与视觉树。
    /// 窗口外观会话接管 BaseWindow 后可继续复用本类，或改为自行调用 WindowThemeApplier。
    /// </summary>
    public sealed class ThemeRuntimeHost
    {
        private readonly Window _window;
        private readonly IThemeService _theme;
        private readonly string? _regionKey;

        private ThemeRuntimeHost(Window window, IThemeService theme, string? regionKey)
        {
            _window = window;
            _theme = theme;
            _regionKey = regionKey;
        }

        /// <summary>绑定窗口并立即应用一次主题。</summary>
        public static ThemeRuntimeHost Attach(Window window, IThemeService theme, string? regionKey = null)
        {
            ArgumentNullException.ThrowIfNull(window);
            ArgumentNullException.ThrowIfNull(theme);

            var host = new ThemeRuntimeHost(window, theme, regionKey);
            theme.ThemeChanged += host.OnThemeChanged;
            if (window.Content is FrameworkElement root)
            {
                root.Loaded += host.OnRootLoaded;
            }
            host.Apply();
            return host;
        }

        /// <summary>应用窗口层样式与视觉树令牌。</summary>
        public void Apply()
        {
            WindowThemeApplier.Apply(_window, _theme.ResolveWindow());
            ThemeResourceBridge.Apply(_theme);
            if (_window.Content is FrameworkElement root)
            {
                ThemeVisualTree.Apply(root, _theme, _regionKey);
            }
        }

        private void OnThemeChanged(object? sender, EventArgs e) => Apply();

        private void OnRootLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement root)
            {
                root.Loaded -= OnRootLoaded;
            }
            Apply();
        }
    }
}
