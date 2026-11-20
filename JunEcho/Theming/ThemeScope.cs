using System;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace JunEcho.Theming
{
    /// <summary>
    /// 页面主题作用域入口。
    /// 显式模式：<c>ThemeScope.Attach(this, theme, "page.script")</c>；
    /// XAML 糖：<c>theming:ThemeScope.Region="page.script"</c>（等价于 Attach）。
    /// 只负责作用域生命周期与下发，不涉及窗口级 Opacity/Backdrop。
    /// </summary>
    public static class ThemeScope
    {
        private static readonly ConditionalWeakTable<FrameworkElement, ThemeScopeHost> _hosts = new();

        /// <summary>
        /// 作用域键附加属性。设置即挂载，Unloaded 自动退订，重新 Loaded 自动重挂。
        /// </summary>
        public static readonly DependencyProperty RegionProperty = DependencyProperty.RegisterAttached(
            "Region",
            typeof(string),
            typeof(ThemeScope),
            new PropertyMetadata(null, OnRegionChanged));

        public static string? GetRegion(DependencyObject element) => (string?)element.GetValue(RegionProperty);

        public static void SetRegion(DependencyObject element, string? value) => element.SetValue(RegionProperty, value);

        /// <summary>
        /// 显式挂载主题作用域。幂等：同一元素重复调用返回同一句柄并更新作用域键。
        /// 独立窗口（不在主窗口根树内）传 reapplyOnThemeChanged = true。
        /// </summary>
        public static ThemeScopeHost Attach(
            FrameworkElement root,
            IThemeService theme,
            string? regionKey = null,
            bool reapplyOnThemeChanged = false)
        {
            ArgumentNullException.ThrowIfNull(root);
            ArgumentNullException.ThrowIfNull(theme);

            if (_hosts.TryGetValue(root, out var existing) && !existing.IsDisposed)
            {
                existing.UpdateRegion(regionKey);
                if (reapplyOnThemeChanged)
                {
                    existing.ReapplyOnThemeChanged = true;
                }
                return existing;
            }

            var host = new ThemeScopeHost(root, theme, regionKey)
            {
                ReapplyOnThemeChanged = reapplyOnThemeChanged
            };
            _hosts.Remove(root);
            _hosts.Add(root, host);
            root.Loaded += host.OnRootLoaded;
            root.Unloaded += host.OnRootUnloaded;

            if (root.IsLoaded)
            {
                host.ApplyNow();
            }

            return host;
        }

        /// <summary>取已挂载的句柄；未挂载或已退订时返回 null。</summary>
        public static ThemeScopeHost? GetHost(FrameworkElement root)
        {
            if (root is null)
            {
                return null;
            }

            return _hosts.TryGetValue(root, out var host) && !host.IsDisposed ? host : null;
        }

        internal static void Detach(FrameworkElement root, ThemeScopeHost host)
        {
            if (_hosts.TryGetValue(root, out var current) && ReferenceEquals(current, host))
            {
                _hosts.Remove(root);
            }
        }

        private static void OnRegionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement root)
            {
                return;
            }

            // 页面可能被缓存复用：每次 Loaded 都确保已挂载。
            root.Loaded -= OnAttachedRootLoaded;
            root.Loaded += OnAttachedRootLoaded;

            if (root.IsLoaded)
            {
                TryAttachFromProperty(root);
            }
        }

        private static void OnAttachedRootLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement root)
            {
                TryAttachFromProperty(root);
            }
        }

        private static void TryAttachFromProperty(FrameworkElement root)
        {
            var regionKey = GetRegion(root);
            if (string.IsNullOrWhiteSpace(regionKey))
            {
                return;
            }

            var theme = ResolveTheme();
            if (theme is null)
            {
                return;
            }

            Attach(root, theme, regionKey);
        }

        private static IThemeService? ResolveTheme()
        {
            try
            {
                return App.Current?.Services.GetService<IThemeService>();
            }
            catch (InvalidOperationException)
            {
                // 应用尚未初始化时静默跳过，Loaded 时会再次尝试。
                return null;
            }
        }
    }
}
