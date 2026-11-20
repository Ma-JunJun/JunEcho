using System;

using CommonModel.Theming;

using Microsoft.UI.Xaml;

namespace JunEcho.Theming
{
    /// <summary>
    /// 页面主题作用域句柄。负责声明式/显式挂载后的下发、弹层补刷与退订。
    /// 窗口根主干的重放由 ThemeRuntimeHost 负责，这里默认不重复重放。
    /// </summary>
    public sealed class ThemeScopeHost : IDisposable
    {
        private readonly FrameworkElement _root;
        private readonly IThemeService _theme;

        internal ThemeScopeHost(FrameworkElement root, IThemeService theme, string? regionKey)
        {
            _root = root;
            _theme = theme;
            RegionKey = regionKey;
            _theme.ThemeChanged += OnThemeChanged;
        }

        /// <summary>作用域键，例如 page.script。</summary>
        public string? RegionKey { get; private set; }

        /// <summary>
        /// 是否在 ThemeChanged 时重放下标页面主干。
        /// 默认 false：窗口根已由 ThemeRuntimeHost 整树重放；
        /// 仅当宿主不在窗口根视觉树内（独立 Window/弹层页）时设为 true。
        /// </summary>
        public bool ReapplyOnThemeChanged { get; set; }

        /// <summary>是否已退订。</summary>
        public bool IsDisposed { get; private set; }

        /// <summary>
        /// 每次下发完成后触发（引擎派发，订阅方只接受）。
        /// 独立窗口可在此重取 <see cref="ThemeOverlay"/> 的表面值。
        /// </summary>
        public event EventHandler? Applied;

        /// <summary>立即对根子树下发主题。</summary>
        public void ApplyNow()
        {
            if (IsDisposed)
            {
                return;
            }

            ThemeVisualTree.Apply(_root, _theme, RegionKey);
            Applied?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>立即对所有打开的弹层（ContentDialog/Flyout/Menu）下发主题。</summary>
        public void ApplyPopups()
        {
            if (IsDisposed)
            {
                return;
            }

            ThemeVisualTree.ApplyOpenPopups(_root.XamlRoot, _theme, RegionKey);
        }

        /// <summary>下一帧再对弹层下发主题（ShowAt/ShowAsync 之后调用）。</summary>
        public void ApplyPopupsDeferred()
        {
            if (IsDisposed)
            {
                return;
            }

            var dispatcher = _root.DispatcherQueue;
            if (dispatcher is null || !dispatcher.TryEnqueue(() => ApplyPopups()))
            {
                ApplyPopups();
            }
        }

        /// <summary>更新作用域键并立即重放。</summary>
        public void UpdateRegion(string? regionKey)
        {
            RegionKey = regionKey;
            ApplyNow();
        }

        internal void OnRootLoaded(object sender, RoutedEventArgs e) => ApplyNow();

        internal void OnRootUnloaded(object sender, RoutedEventArgs e) => Dispose();

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (ReapplyOnThemeChanged)
            {
                ApplyNow();
            }

            // 弹层不在窗口根视觉树内，始终补一次。
            ApplyPopupsDeferred();
        }

        public void Dispose()
        {
            if (IsDisposed)
            {
                return;
            }

            IsDisposed = true;
            _theme.ThemeChanged -= OnThemeChanged;
            _root.Loaded -= OnRootLoaded;
            _root.Unloaded -= OnRootUnloaded;
            ThemeScope.Detach(_root, this);
        }
    }
}
