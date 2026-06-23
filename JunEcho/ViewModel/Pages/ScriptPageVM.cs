using CommunityToolkit.Mvvm.ComponentModel;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Services;
using JunEcho.Services.Impl;
using JunEcho.Model.Entities.Navigation;
using Microsoft.UI.Dispatching;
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
    private readonly ScriptService _scriptService;

    [ObservableProperty]
    private ObservableCollection<NavigationItem> titles = [];

    [ObservableProperty]
    NavigationItem? selectdItem;

    [ObservableProperty]
    Chat? selectedChat;

    // Root Chat list bound to TreeView.ItemsSource
    public ObservableCollection<Chat> RootChats { get; } = [];

    public ScriptPageVM(ScriptService scriptService)
    {
        _scriptService = scriptService;

        foreach (var item in _scriptService.GetTitles())
        {
            titles.Add(new NavigationItem
            {
                NavType = NavigationItemTypes.Content,
                DisplayName = item.PDisplayName,
                IconPath = Enum.Parse<Symbol>(item.PIconPath),
                TagName = item.PId
            });
        }

        // Trigger OnSelectdItemChanged to load the first tree
        if (titles.Count > 0)
            SelectdItem = titles[0];
    }

    // Build full Chat tree from memory cache (no DB queries)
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

    // Get root-level Chat list immediately (no children populated)
    public List<Chat> GetRootChats()
    {
        return _scriptService.GetScripts(selectdItem.TagName) ?? [];
    }

    // Sync recursive fill (DB queries per level)
    public void FillChildrenSync(Chat chat)
    {
        var children = _scriptService.GetScripts(chat.CId);
        if (children != null)
        {
            foreach (var child in children)
            {
                FillChildrenSync(child);
                chat.Children.Add(child);
            }
        }
    }

    // In-memory recursive fill from preloaded cache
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

    // Switch script (including first load), full tree refresh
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
            _ = LoadRemainingAsync(rootChats, DispatcherQueue.GetForCurrentThread());
    }

    // Background async fill for remaining roots
    private async Task LoadRemainingAsync(List<Chat> rootChats, DispatcherQueue dispatcher)
    {
        var fullTree = await BuildFullTreeAsync();
        dispatcher.TryEnqueue(() =>
        {
            for (int i = 1; i < fullTree.Count && i < rootChats.Count; i++)
            {
                rootChats[i].Children.Clear();
                foreach (var child in fullTree[i].Children)
                    rootChats[i].Children.Add(child);
            }
        });
    }

    // After drag-drop, find new parent in tree and update DB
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
            return; // parent not found
        }

        if (dragged.CParent == newParentId) return; // no change

        await _scriptService.UpdateChatParentAsync(dragged.CId, newParentId);
        dragged.CParent = newParentId;
    }

    // Recursively find direct parent of target in the tree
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


