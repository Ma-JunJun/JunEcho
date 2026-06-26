using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommonModel.Entities.Navigation.Impl;
using JunEcho.Services;
using CommonModel.Entities.Navigation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using SqlClient.Entity;
using Win32Library.Window;

using CommonModel.Common.Enums;

namespace JunEcho.ViewModel.Pages;

partial class ScriptPageVM : ObservableObject
{
    private readonly IScriptService _scriptService;
    private readonly IDispatcherService _dispatcher;

    [ObservableProperty]
    private ObservableCollection<NavigationItem> titles = [];

    [ObservableProperty]
    NavigationItem? selectdItem;

    [ObservableProperty]
    Chat? selectedChat;

    public ObservableCollection<Chat> RootChats { get; } = [];

    public bool CanDeleteScript => titles.Count > 1;

    private readonly IAdsorptionSettings _adsorption;
    private readonly IWindowAdsorptionService _windowAdsorption;
    private static readonly Random _rng = new();

    public ScriptPageVM(IScriptService scriptService, IDispatcherService dispatcher, IAdsorptionSettings adsorption, IWindowAdsorptionService windowAdsorption)
    {
        _scriptService = scriptService;
        _dispatcher = dispatcher;
        _adsorption = adsorption;
        _windowAdsorption = windowAdsorption;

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
    }

    // ── CRUD: Script ──

    [RelayCommand]
    private async Task DeleteScript(NavigationItem script)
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
        OnPropertyChanged(nameof(CanDeleteScript));
        }
    }

    /// <summary>Called from code-behind after dialog returns text.</summary>
        public async Task EditScriptAsync(NavigationItem script, string newName)
        {
            if (script?.TagName == null) return;
            script.DisplayName = newName;
            await _scriptService.UpdateScriptTitleAsync(new ScriptTitle
        {
            PId = script.TagName,
            PDisplayName = newName,
            PIconPath = script.Icon.ToString(),
            PShow = 1,
            PType = ""
        });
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
    }

        public async Task EditChatAsync(Chat chat, string newContent)
        {
            if (chat?.CId == null) return;
            chat.CContent = newContent;
            await _scriptService.UpdateChatContentAsync(chat.CId, newContent);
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
        _dispatcher.TryEnqueue(() =>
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
        if (chat != selectedChat) return;
        var leaf = FindRandomLeaf(chat);
        if (leaf == null) return;
        if (_adsorption.AdsorptionState)
        {
            var hwnd = _windowAdsorption?.ActiveTarget?.CaretHwnd;
            if (hwnd != null) WindowHelper.SendText((nint)hwnd, leaf.CContent, true);
        }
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



