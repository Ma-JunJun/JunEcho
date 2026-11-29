using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommonModel.Entities.Navigation.Impl;
using JunEcho.Services;
using CommonModel.Entities.Navigation;
using Microsoft.UI.Dispatching;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using SqlClient.Entity;
using Win32Library.Window;

using CommonModel.Common.Enums;
using CommonModel.Common.Navigation;
using CommonModel.Settings;
using CommonModel.Theming;
using JunEcho.Localization;
using JunEcho.Threading;
using JunEcho.Model.Entities;

namespace JunEcho.ViewModel.Pages;

public partial class ScriptPageVM : ObservableObject, IDetachable
{
    private readonly IScriptService _scriptService;
    private readonly DispatcherQueue? _uiQueue = UiThread.Capture();
    private readonly Lazy<INotificationService> _notifications;

    [ObservableProperty]
    private ObservableCollection<NavigationItem> titles = [];

    [ObservableProperty]
    NavigationItem? selectdItem;

    [ObservableProperty]
    Chat? selectedChat;

    [ObservableProperty]
    private bool isLoading;


    public ObservableCollection<Chat> RootChats { get; } = [];

    public bool CanDeleteScript => titles.Count > 1;

    private readonly IAdsorptionSettings _adsorption;
    private readonly IWindowAdsorptionService _windowAdsorption;
    private readonly IAppSettingsService _settings;
    private readonly ILocalizationService _localization;
    private static readonly Random _rng = new();
    private nint _boundRootHwnd;
    private bool _detached;
    private bool _randomSendFromParent;

    public ScriptPageVM(IScriptService scriptService, IAdsorptionSettings adsorption, IWindowAdsorptionService windowAdsorption, Lazy<INotificationService> notifications, IAppSettingsService settings, ILocalizationService localization)
    {
        IsLoading = true;
        _scriptService = scriptService;
        _adsorption = adsorption;
        _windowAdsorption = windowAdsorption;
        _notifications = notifications;
        _settings = settings;
        _localization = localization;
        _randomSendFromParent = settings.ScriptRandomSendFromParent;
        _settings.Changed += OnSettingsChanged;
        _windowAdsorption.TargetEntered += OnTargetEntered;
        _windowAdsorption.TargetLeft += OnTargetLeft;
        foreach (var item in _scriptService.GetTitles())
        {
            titles.Add(new NavigationItem
            {
                NavType = NavigationItemTypes.Content,
                DisplayName = item.PDisplayName,
                Icon = Enum.Parse<NavigationIcon>(item.PIconPath),
                TagName = item.PId
            });
        }

        if (titles.Count > 0)
            SelectdItem = titles[0];
        OnPropertyChanged(nameof(CanDeleteScript));
        IsLoading = false;
    }

    // ── CRUD: Script ──

    /// <summary>统计脚本页下所有层级的话术条数（只读，用于删除前确认）。</summary>
    public int CountDescendantChats(NavigationItem script)
        => script?.TagName is null ? 0 : CollectChatIdsUnderScript(script.TagName).Count;

    /// <summary>确认后删除脚本页，连带删除整棵子树（沿用原有语义）。</summary>
    public async Task DeleteScriptAsync(NavigationItem script)
    {
        if (script?.TagName == null) return;
        var ids = CollectChatIdsUnderScript(script.TagName);
        await _scriptService.DeleteChatsAsync(ids);
        await _scriptService.SoftDeleteScriptTitleAsync(script.TagName);
        titles.Remove(script);
        OnPropertyChanged(nameof(CanDeleteScript));
        if (selectdItem == script)
        {
            RootChats.Clear();
            if (titles.Count > 0) SelectdItem = titles[0];
        }
        _notifications.Value.Show(new NoticeRequest(
            NoticeLevel.Success,
            _localization.Format("Script_DeletedPageMessage", script.DisplayName),
            _localization.Get("Common_DeleteSuccess"),
            DedupeKey: ScriptPageNoticeKeys.PageDelete,
            DedupeMode: DedupeMode.Merge,
            Scope: ScriptPageNoticeKeys.Scope));
    }

    /// <summary>Called from code-behind after dialog returns text.</summary>
    public async Task EditScriptAsync(NavigationItem script, string newName)
    {
        if (script?.TagName == null) return;
        var oldName = script.DisplayName;
        script.DisplayName = newName;
        await _scriptService.UpdateScriptTitleAsync(new ScriptTitle
        {
            PId = script.TagName,
            PDisplayName = newName,
            PIconPath = script.Icon.ToString(),
            PShow = 1,
            PType = ""
        });
        _notifications.Value.Show(new NoticeRequest(
            NoticeLevel.Success,
            _localization.Format("Script_RenamedMessage", oldName, newName),
            _localization.Get("Common_UpdateSuccess"),
            DedupeKey: ScriptPageNoticeKeys.PageRename,
            DedupeMode: DedupeMode.Merge,
            Scope: ScriptPageNoticeKeys.Scope));
    }

    public async Task AddScriptAsync(string name, string type = "", string iconPath = "Message")
    {
        var id = Guid.NewGuid().ToString("N");
        var title = new ScriptTitle
        {
            PId = id, PType = type, PDisplayName = name,
            PIconPath = iconPath, PShow = 1
        };
        await _scriptService.InsertScriptTitleAsync(title);
        titles.Add(new NavigationItem
        {
            NavType = NavigationItemTypes.Content,
            DisplayName = name,
            Icon = Enum.Parse<NavigationIcon>(iconPath),
            TagName = id
        });
        _notifications.Value.Show(new NoticeRequest(
            NoticeLevel.Success,
            _localization.Format("Script_AddedPageMessage", name),
            _localization.Get("Common_AddSuccess"),
            DedupeKey: ScriptPageNoticeKeys.PageAdd,
            DedupeMode: DedupeMode.Merge,
            Scope: ScriptPageNoticeKeys.Scope));
    }

    // ── CRUD: Chat ──

    [RelayCommand]
    private async Task DeleteChat(Chat chat)
    {
        if (chat?.CId == null) return;
        var ids = new List<string>();
        CollectDescendantIds(chat, ids);
        await _scriptService.DeleteChatsAsync(ids);
        if (!RootChats.Remove(chat))
        {
            var p = FindParentInTree(chat, RootChats);
            p?.Children.Remove(chat);
            p?.NotifyChildrenChanged();
        }
        if (SelectedChat == chat) SelectedChat = null;
        _notifications.Value.Show(new NoticeRequest(
            NoticeLevel.Success,
            _localization.Get("Script_ChatDeleted"),
            _localization.Get("Common_DeleteSuccess"),
            DedupeKey: ScriptPageNoticeKeys.ChatDelete,
            DedupeMode: DedupeMode.Merge,
            Scope: ScriptPageNoticeKeys.Scope));
    }

    public async Task EditChatAsync(Chat chat, string newContent)
    {
        if (chat?.CId == null) return;
        chat.CContent = newContent;
        await _scriptService.UpdateChatContentAsync(chat.CId, newContent);
        _notifications.Value.Show(new NoticeRequest(
            NoticeLevel.Success,
            _localization.Get("Script_ChatUpdated"),
            _localization.Get("Common_UpdateSuccess"),
            DedupeKey: ScriptPageNoticeKeys.ChatEdit,
            DedupeMode: DedupeMode.Merge,
            Scope: ScriptPageNoticeKeys.Scope));
    }

    public async Task<Chat> AddChatAsync(string content, Chat? parentChat = null)
    {
        var chat = new Chat
        {
            CId = Guid.NewGuid().ToString("N"),
            CParent = parentChat?.CId ?? selectdItem?.TagName ?? "",
            CContent = content
        };
        await _scriptService.InsertChatAsync(chat);
        if (parentChat != null) parentChat.Children.Add(chat);
        else RootChats.Add(chat);
        parentChat?.NotifyChildrenChanged();
        _notifications.Value.Show(new NoticeRequest(
            NoticeLevel.Success,
            _localization.Get("Script_ChatAdded"),
            _localization.Get("Common_AddSuccess"),
            DedupeKey: ScriptPageNoticeKeys.ChatAdd,
            DedupeMode: DedupeMode.Merge,
            Scope: ScriptPageNoticeKeys.Scope));
        return chat;
    }

    // ── Tree helpers ──

    private static void CollectDescendantIds(Chat chat, List<string> ids)
    {
        if (chat.CId != null) ids.Add(chat.CId);
        foreach (var c in chat.Children) CollectDescendantIds(c, ids);
    }

    private static Chat? FindParentInTree(Chat target, IEnumerable<Chat> nodes)
    {
        foreach (var n in nodes)
        {
            if (n.Children.Contains(target)) return n;
            var f = FindParentInTree(target, n.Children);
            if (f != null) return f;
        }
        return null;
    }

    // ── Build / fill ──

    public async Task<List<Chat>> BuildFullTreeAsync()
    {
        return await Task.Run(() =>
        {
            var all = _scriptService.GetAllChats();
            var byParent = all.GroupBy(c => c.CParent).ToDictionary(g => g.Key, g => g.ToList());
            var roots = byParent.GetValueOrDefault(selectdItem?.TagName) ?? [];
            foreach (var r in roots) FillFromCache(r, byParent);
            return roots;
        });
    }

    private void FillFromCache(Chat chat, Dictionary<string, List<Chat>> byParent)
    {
        if (byParent.TryGetValue(chat.CId, out var kids))
            foreach (var k in kids) { FillFromCache(k, byParent); chat.Children.Add(k); }
    }

    partial void OnSelectdItemChanged(NavigationItem value)
    {
        if (value == null) return;
        _ = LoadTreeAsync(value);
    }

    private async Task LoadTreeAsync(NavigationItem value)
    {
        var full = await BuildFullTreeAsync();
        UiThread.TryInvoke(_uiQueue, () =>
        {
            if (selectdItem != value) return;
            RootChats.Clear();
            foreach (var r in full) RootChats.Add(r);
        });
    }

    private List<string> CollectChatIdsUnderScript(string scriptId)
    {
        var ids = new List<string>();
        var queue = new Queue<string>();
        queue.Enqueue(scriptId);
        while (queue.Count > 0)
        {
            var parentId = queue.Dequeue();
            foreach (var child in _scriptService.GetChatsByParent(parentId))
            {
                ids.Add(child.CId);
                queue.Enqueue(child.CId);
            }
        }
        return ids;
    }

    private static Chat? FindRandomLeaf(Chat chat)
    {
        if (chat.Children.Count == 0) return chat;
        var shuffled = chat.Children.OrderBy(_ => _rng.Next()).ToList();
        foreach (var child in shuffled)
        {
            var leaf = FindRandomLeaf(child);
            if (leaf != null) return leaf;
        }
        return null;
    }

    public void OnChatTapped(Chat chat)
    {
        var isLeaf = chat.Children.Count == 0;

        // 关闭"父目录随机发送"时，点击目录不发送任何内容，交回默认的展开/收起。
        if (!isLeaf && !_randomSendFromParent)
            return;

        var leaf = isLeaf ? chat : FindRandomLeaf(chat);
        if (leaf is null)
            return; // 防御：树数据异常时静默不发送，避免空引用
        if (_adsorption.AdsorptionState)
        {
            var hwnd = _windowAdsorption?.ActiveTarget?.CaretHwnd;
            if (hwnd != null)
            {
                WindowHelper.SendText((nint)hwnd, leaf.CContent, true);
                _notifications.Value.Show(new NoticeRequest(
                    NoticeLevel.Success,
                    _localization.Get("Script_ChatSent"),
                    _localization.Get("Common_SendSuccess"),
                    DedupeKey: ScriptPageNoticeKeys.ChatSend,
                    DedupeMode: DedupeMode.Merge,
                    Scope: ScriptPageNoticeKeys.Scope,
                    Silent: true));
                return;
            }

            _notifications.Value.Show(new NoticeRequest(
                NoticeLevel.Error,
                _localization.Get("Script_NoTarget"),
                _localization.Get("Common_SendFailed"),
                DedupeKey: ScriptPageNoticeKeys.ChatSendFailed,
                DedupeMode: DedupeMode.Merge,
                Scope: ScriptPageNoticeKeys.Scope));
            return;
        }
        _notifications.Value.Show(new NoticeRequest(
            NoticeLevel.Warning,
            _localization.Get("Script_NoAdsorption"),
            _localization.Get("Common_Warning"),
            DedupeKey: ScriptPageNoticeKeys.ChatSendNoAdsorption,
            DedupeMode: DedupeMode.Merge,
            Scope: ScriptPageNoticeKeys.Scope));
    }

    /// <summary>
    /// 这两类提示属于纯操作反馈（未选中、吸附未开启），已收敛到全局通知服务。
    /// </summary>

    // ── 目标窗口 → 话术页绑定 ──

    private void OnTargetEntered(AdsorptionTargetInfo info)
    {
        // 事件可能来自监控线程，切页与读设置统一回 UI 线程。
        UiThread.TryInvoke(_uiQueue, () => TryApplyScriptPageBinding(info));
    }

    private void OnTargetLeft()
    {
        UiThread.TryInvoke(_uiQueue, () => _boundRootHwnd = 0);
    }

    /// <summary>
    /// 目标进入时按最新设置快照匹配绑定页并切换。同一根窗口只生效一次，
    /// 用户随后手动选页不会被抢回，直到下一次目标进入。
    /// </summary>
    private void TryApplyScriptPageBinding(AdsorptionTargetInfo info)
    {
        if (_boundRootHwnd != 0 && info.RootHwnd == _boundRootHwnd) return;

        // 现取快照，不缓存：设置页改完绑定后，下一次进入即生效。
        var binding = FindBestBinding(_settings.ScriptPageBindings, info.ProcessName, info.WindowTitle);
        if (binding is null) return;

        var target = titles.FirstOrDefault(t => string.Equals(t.TagName, binding.ScriptPageId, StringComparison.Ordinal));
        if (target is null) return; // 页已删除或不存在：忽略本次，不改变当前选择

        _boundRootHwnd = info.RootHwnd;
        SelectdItem = target;
    }

    /// <summary>最长 Match 优先，等长按列表顺序（不覆盖先出现者）；进程名或标题包含即命中。</summary>
    private static WindowScriptBinding? FindBestBinding(
        IReadOnlyList<WindowScriptBinding> bindings,
        string processName,
        string windowTitle)
    {
        WindowScriptBinding? best = null;
        var bestLength = -1;
        foreach (var binding in bindings)
        {
            var match = binding.Match?.Trim();
            if (string.IsNullOrEmpty(match)) continue;
            if (!ContainsIgnoreCase(processName, match) && !ContainsIgnoreCase(windowTitle, match)) continue;
            if (match.Length <= bestLength) continue;

            best = binding;
            bestLength = match.Length;
        }

        return best;
    }

    private static bool ContainsIgnoreCase(string text, string value)
        => !string.IsNullOrEmpty(text) && text.Contains(value, StringComparison.OrdinalIgnoreCase);

    /// <summary>设置变更：命中"父目录随机发送"键时现取最新值，运行中即时生效。</summary>
    private void OnSettingsChanged(object? sender, AppSettingsChangedEventArgs e)
    {
        foreach (var key in e.Keys)
        {
            if (!string.Equals(key, AppSettingsKeys.ScriptRandomSendFromParent, StringComparison.Ordinal))
                continue;

            _randomSendFromParent = _settings.ScriptRandomSendFromParent;
            return;
        }
    }

    /// <summary>页面卸载时退订并停表；可重复调用。</summary>
    public void Detach()
    {
        if (_detached) return;
        _detached = true;

        _settings.Changed -= OnSettingsChanged;
        _windowAdsorption.TargetEntered -= OnTargetEntered;
        _windowAdsorption.TargetLeft -= OnTargetLeft;
    }

    public async Task OnNodeDroppedAsync(Chat dragged)
    {
        var p = FindParentInTree(dragged, RootChats);
        var newParent = p?.CId ?? (RootChats.Contains(dragged) ? selectdItem?.TagName : null);
        if (newParent == null || dragged.CParent == newParent) return;
        await _scriptService.UpdateChatParentAsync(dragged.CId, newParent);
        dragged.CParent = newParent;
    }
}

/// <summary>话术页通知的去重键与作用域，集中管理避免散落字符串。</summary>
internal static class ScriptPageNoticeKeys
{
    // 与主题区域共用同一页作用域名，走公共门的工厂而不是另写字符串。
    public static readonly string Scope = ThemeKeys.Page("script");
    public const string PageDelete = "script.page.delete";
    public const string PageRename = "script.page.rename";
    public const string PageAdd = "script.page.add";
    public const string ChatDelete = "script.chat.delete";
    public const string ChatEdit = "script.chat.edit";
    public const string ChatAdd = "script.chat.add";
    public const string ChatSend = "script.chat.send";
    public const string ChatSendFailed = "script.chat.send.failed";
    public const string ChatSendNoAdsorption = "script.chat.send.no-adsorption";
}



