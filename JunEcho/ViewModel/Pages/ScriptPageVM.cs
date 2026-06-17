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

        selectdItem = titles[0];
    }

    /// <summary>ViewModel 统一入口：加载树数据并启动后台加载。</summary>
    public async Task InitializeAsync(DispatcherQueue dispatcher)
    {
        var rootChats = GetRootChats();
        if (rootChats.Count == 0) return;

        // 第一棵树同步填充，其余留空
        foreach (var chat in rootChats)
            RootChats.Add(chat);
        FillChildrenSync(rootChats[0]);

        // 其余树后台加载
        if (rootChats.Count > 1)
            _ = LoadRemainingAsync(rootChats, dispatcher);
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

    /// <summary>切换脚本时刷新树。</summary>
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
}
