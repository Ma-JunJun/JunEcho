using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Services;
using JunEcho.Model.Entities.Navigation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using SqlClient.Entity;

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

    public ScriptPageVM(IScriptService scriptService, IDispatcherService dispatcher)
    {
        _scriptService = scriptService;
        _dispatcher = dispatcher;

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
        await _scriptService.DeleteScriptTitleAsync(script.TagName);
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
        // Force UI refresh: NavigationItem has no INPC
        var idx = titles.IndexOf(script);
        if (idx >= 0) { titles.RemoveAt(idx); titles.Insert(idx, script); }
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
        foreach (var id in ids) await _scriptService.DeleteChatAsync(id);
        if (!RootChats.Remove(chat))
        {
            var p = FindParentInTree(chat, RootChats);
            p?.Children.Remove(chat);
        }
        if (SelectedChat == chat) SelectedChat = null;
    }

    public async Task EditChatAsync(Chat chat, string newContent)
    {
        if (chat?.CId == null) return;
        chat.CContent = newContent;
        // Force UI refresh: Chat has no INPC — replace in parent collection
        if (RootChats.Contains(chat))
        {
            var ci = RootChats.IndexOf(chat);
            if (ci >= 0) { RootChats.RemoveAt(ci); RootChats.Insert(ci, chat); }
        }
        else
        {
            var p = FindParentInTree(chat, RootChats);
            if (p != null)
            {
                var ci = p.Children.IndexOf(chat);
                if (ci >= 0) { p.Children.RemoveAt(ci); p.Children.Insert(ci, chat); }
            }
        }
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

    public List<Chat> GetRootChats() =>
        [.. _scriptService.GetChatsByParent(selectdItem?.TagName)];

    public void FillChildrenSync(Chat chat)
    {
        var kids = _scriptService.GetChatsByParent(chat.CId);
        if (kids == null) return;
        foreach (var k in kids) { FillChildrenSync(k); chat.Children.Add(k); }
    }

    private void FillFromCache(Chat chat, Dictionary<string, List<Chat>> byParent)
    {
        if (byParent.TryGetValue(chat.CId, out var kids))
            foreach (var k in kids) { FillFromCache(k, byParent); chat.Children.Add(k); }
    }

    partial void OnSelectdItemChanged(NavigationItem value)
    {
        if (value == null) return;
        RootChats.Clear();
        var roots = GetRootChats();
        if (roots.Count == 0) return;
        foreach (var r in roots) RootChats.Add(r);
        FillChildrenSync(roots[0]);
        if (roots.Count > 1) _ = LoadRest(roots);
    }

    private async Task LoadRest(List<Chat> roots)
    {
        var full = await BuildFullTreeAsync();
        _dispatcher.TryEnqueue(() =>
        {
            for (int i = 1; i < full.Count && i < roots.Count; i++)
            {
                roots[i].Children.Clear();
                foreach (var c in full[i].Children) roots[i].Children.Add(c);
            }
        });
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


