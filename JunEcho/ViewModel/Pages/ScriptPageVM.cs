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
    }

    [RelayCommand]
    private async Task DeleteScript(NavigationItem script)
    {
        if (script?.TagName == null) return;
        await _scriptService.DeleteScriptTitleAsync(script.TagName);

        titles.Remove(script);

        if (selectdItem == script)
        {
            RootChats.Clear();
            if (titles.Count > 0)
                SelectdItem = titles[0];
        }
    }

    [RelayCommand]
    private async Task DeleteChat(Chat chat)
    {
        if (chat?.CId == null) return;

        // Collect all descendant IDs (self + children recursively)
        var idsToDelete = new List<string>();
        CollectDescendantIds(chat, idsToDelete);

        // Delete all from DB
        foreach (var id in idsToDelete)
            await _scriptService.DeleteChatAsync(id);

        // Remove subtree from tree — children go with the parent
        if (!RootChats.Remove(chat))
        {
            var parent = FindParentInTree(chat, RootChats);
            parent?.Children.Remove(chat);
        }

        if (SelectedChat == chat)
            SelectedChat = null;
    }

    private static void CollectDescendantIds(Chat chat, List<string> ids)
    {
        if (chat.CId != null)
            ids.Add(chat.CId);
        foreach (var child in chat.Children)
            CollectDescendantIds(child, ids);
    }

    public async Task<Chat> AddChatAsync(string content, Chat? parentChat)
    {
        var chat = new Chat
        {
            CId = Guid.NewGuid().ToString("N"),
            CParent = parentChat?.CId ?? selectdItem.TagName ?? "",
            CContent = content,
        };

        await _scriptService.InsertChatAsync(chat);

        if (parentChat != null)
            parentChat.Children.Add(chat);
        else
            RootChats.Add(chat);

        return chat;
    }

    public async Task<List<Chat>> BuildFullTreeAsync()
    {
        return await Task.Run(() =>
        {
            var allChats = _scriptService.GetAllChats();
            var byParent = allChats.GroupBy(c => c.CParent)
                                   .ToDictionary(g => g.Key, g => g.ToList());

            var roots = byParent.GetValueOrDefault(selectdItem.TagName) ?? [];
            foreach (var root in roots)
                FillChildrenFromCache(root, byParent);

            return roots;
        });
    }

    public List<Chat> GetRootChats()
    {
        return [.. _scriptService.GetChatsByParent(selectdItem.TagName)];
    }

    public void FillChildrenSync(Chat chat)
    {
        var children = _scriptService.GetChatsByParent(chat.CId);
        if (children != null)
        {
            foreach (var child in children)
            {
                FillChildrenSync(child);
                chat.Children.Add(child);
            }
        }
    }

    public void FillChildrenFromCache(Chat chat, Dictionary<string, List<Chat>> byParent)
    {
        if (byParent.TryGetValue(chat.CId, out var children))
        {
            foreach (var child in children)
            {
                FillChildrenFromCache(child, byParent);
                chat.Children.Add(child);
            }
        }
    }

    partial void OnSelectdItemChanged(NavigationItem value)
    {
        if (value == null) return;
        RootChats.Clear();

        var rootChats = GetRootChats();
        if (rootChats.Count == 0) return;

        foreach (var chat in rootChats)
            RootChats.Add(chat);
        FillChildrenSync(rootChats[0]);

        if (rootChats.Count > 1)
            _ = LoadRemainingAsync(rootChats);
    }

    private async Task LoadRemainingAsync(List<Chat> rootChats)
    {
        var fullTree = await BuildFullTreeAsync();
        _dispatcher.TryEnqueue(() =>
        {
            for (int i = 1; i < fullTree.Count && i < rootChats.Count; i++)
            {
                rootChats[i].Children.Clear();
                foreach (var child in fullTree[i].Children)
                    rootChats[i].Children.Add(child);
            }
        });
    }

    public async Task OnNodeDroppedAsync(Chat dragged)
    {
        var newParent = FindParentInTree(dragged, RootChats);
        string newParentId;

        if (newParent != null)
        {
            newParentId = newParent.CId ?? "";
        }
        else if (RootChats.Contains(dragged))
        {
            newParentId = selectdItem.TagName ?? "";
        }
        else
        {
            return;
        }

        if (dragged.CParent == newParentId) return;

        await _scriptService.UpdateChatParentAsync(dragged.CId, newParentId);
        dragged.CParent = newParentId;
    }

    private static Chat? FindParentInTree(Chat target, IEnumerable<Chat> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.Children.Contains(target))
                return node;
            var found = FindParentInTree(target, node.Children);
            if (found != null)
                return found;
        }
        return null;
    }
}








