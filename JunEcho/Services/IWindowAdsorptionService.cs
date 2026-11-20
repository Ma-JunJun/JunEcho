using JunEcho.Model.Entities;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

using System;
using System.Collections.Generic;

using Win32Library.Common.Core;
using Win32Library.Window;

namespace JunEcho.Services
{
    /// <summary>
    /// Manages window adsorption: monitors input focus and repositions the window to follow the target.
    /// </summary>
    public interface IWindowAdsorptionService : IDisposable
    {
        /// <summary>
        /// Attach to a Window. Must be called once before Start().
        /// </summary>
        void Attach(Window window, AppWindow appWindow);

        /// <summary>Start monitoring input focus.</summary>
        void Start();

        /// <summary>Stop monitoring.</summary>
        void Stop();

        /// <summary>Notify that the window rect has changed.</summary>
        void UpdateWindowRect();

        /// <summary>Whether adsorption monitoring is active.</summary>
        bool IsActive { get; }

        /// <summary>Current adsorption window rectangle.</summary>
        WindowRECT WindowRect { get; }

        /// <summary>
        /// Current active target information (set when focus enters a text input, cleared on leave).
        /// Other pages can observe this to react to the target window.
        /// </summary>
        AdsorptionTargetInfo? ActiveTarget { get; }

        /// <summary>Fired when text input focus enters a monitored target window.</summary>
        event Action<AdsorptionTargetInfo>? TargetEntered;

        /// <summary>Fired when text input focus leaves the target window.</summary>
        event Action? TargetLeft;

        /// <summary>
        /// 吸附目标窗口的几何变化（唯一发布方是本服务）。
        /// 浮窗只接受该推送，不自行监听目标窗口矩形。
        /// </summary>
        event Action<WindowRECT>? TargetGeometryChanged;

        /// <summary>Raised when visibility should change. true = show, false = hide.</summary>
        event Action<bool>? VisibilityChanged;

        /// <summary>
        /// 用户开始在本窗口操作（点击输入等）：吸附期间暂停“目标窗口失焦即自动隐藏”，
        /// 直到 <see cref="EndInteraction"/>。
        /// </summary>
        void BeginInteraction();

        /// <summary>
        /// 用户结束本窗口操作。若期间目标窗口已失焦，按原有语义补一次隐藏。
        /// </summary>
        /// <param name="hideIfPending">退出吸附等场景传 false，避免补隐藏。</param>
        void EndInteraction(bool hideIfPending = true);

        /// <summary>当前白名单快照（空集合表示不限制，任何窗口都可吸附）。</summary>
        IReadOnlyList<string> WhitelistPatterns { get; }

        /// <summary>当前黑名单快照（默认含 Explorer/System/Visual/Debug）。</summary>
        IReadOnlyList<string> BlacklistPatterns { get; }

        /// <summary>
        /// 替换吸附过滤规则，运行中立即生效。null 表示该项保持不动，空集合表示清空该项。
        /// 模式按“窗口标题或进程文件名包含该字符串”匹配，大小写不敏感。
        /// </summary>
        void SetFilterPatterns(
            IReadOnlyCollection<string>? whitelist = null,
            IReadOnlyCollection<string>? blacklist = null);
    }
}





