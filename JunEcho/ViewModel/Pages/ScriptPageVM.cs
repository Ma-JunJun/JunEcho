using CommunityToolkit.Mvvm.ComponentModel;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Services;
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
    private readonly ScriptService _scriptService = new();

    [ObservableProperty]
    private ObservableCollection<NavigationItem> titles = [];

    [ObservableProperty]
    NavigationItem selectdItem;

    [ObservableProperty]
    Chat selectedChat;

    /// <summary>根级 Chat 列表（直接绑 TreeView.ItemsSource）</summary>
    public ObservableCollection<Chat> RootChats { get; } = [];

    public ScriptPageVM()
    {
        foreach (var item in _scriptService.GetTitles())
        {
            titles.Add(new NavigationItem
            {
                navType = NavigationItemTypes.Content,
                displayName = item.PDisplayName,
                iconPath = Enum.Parse<Symbol>(item.PIconPath),
                tagName = item.PId
            });
        }

        // 触发 OnSelectdItemChanged → 加载第一棵树
        SelectdItem = titles[0];
    }

    /// <summary>
    /// 后台异步构建完整 Chat 树：一次查出全部 Chat，内存中按 CParent 分组递归建树。
    /// </summary>
    public async Task<List<Chat>> BuildFullTreeAsync()
    {
        return await Task.Run(() =>
        {
            var allChats = _scriptService.GetAllChats();
            var byParent = allChats.GroupBy(c => c.CParent)
                                   .ToDictionary(g => g.Key, g => g.ToList());

            var roots = byParent.GetValueOrDefault(selectdItem.tagName) ?? [];
            foreach (var root in roots)
                FillChildrenFromCache(root, byParent);

            return roots;
        });
    }

    /// <summary>
    /// 同步获取根级 Chat 列表（立即显示用，不含 Children）。
    /// </summary>
    public List<Chat> GetRootChats()
    {
        return _scriptService.GetScripts(selectdItem.tagName) ?? [];
    }

    /// <summary>
    /// 同步递归填充 Chat.Children（仅用于首棵树即时展开，查库递归）。
    /// </summary>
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

    /// <summary>
    /// 内存递归填充 Chat.Children（基于全量缓存，不再查库）。
    /// </summary>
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

    /// <summary>切换脚本（含首次加载），全量刷新树。</summary>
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

    /// <summary>后台异步补充其余树的 Children。</summary>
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

    /// <summary>拖放结束后，从内存树中找到新父级，异步更新数据库 CParent。</summary>
    public async Task OnNodeDroppedAsync(Chat dragged)
    {
        var newParent = FindParentInTree(dragged, RootChats);
        string newParentId;

        if (newParent != null)
        {
            // 拖到某个节点下 → 父级是该节点的 CId
            newParentId = newParent.CId ?? "";
        }
        else if (RootChats.Contains(dragged))
        {
            // 拖到根级别 → 父级是当前脚本 tagName
            newParentId = selectdItem.tagName ?? "";
        }
        else
        {
            return; // 没找到父级，异常情况
        }

        if (dragged.CParent == newParentId) return; // 没变化

        await _scriptService.UpdateChatParentAsync(dragged.CId, newParentId);
        dragged.CParent = newParentId;
    }

    /// <summary>递归在 RootChats 树中查找 chat 的直接父节点。</summary>
    private static Chat FindParentInTree(Chat target, IEnumerable<Chat> nodes)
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
