using CommunityToolkit.Mvvm.ComponentModel;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Services;
using JunEcho.Model.Entities.Navigation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using SqlClient.Entity;

using CommonModel.Common.Enums;
using System.Diagnostics;

namespace JunEcho.ViewModel.Pages;
partial class ScriptPageVM : ObservableObject
{

    private readonly ScriptService _scriptService = new();
    [ObservableProperty]
    private ObservableCollection<NavigationItem> titles = [];
    [ObservableProperty]
    private ObservableCollection<TreeViewNode> nodes = [];

    [ObservableProperty]
    NavigationItem selectdItem;
    [ObservableProperty]
    TreeViewNode trSelectdItem;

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

    /// <summary>
    /// 后台异步构建完整 Chat 树（含递归 Children）。
    /// </summary>
    public async Task<List<Chat>> BuildFullTreeAsync()
    {
        return await Task.Run(() =>
        {
            var roots = new List<Chat>();
            var scripts = _scriptService.GetScripts(selectdItem.tagName);
            if (scripts != null)
            {
                foreach (var chat in scripts)
                {
                    FillChildren(chat);
                    roots.Add(chat);
                }
            }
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
    /// 同步递归填充 Chat.Children（首棵树即时展开用）。
    /// </summary>
    public void FillChildren(Chat chat)
    {
        var children = _scriptService.GetScripts(chat.CId);
        if (children != null)
        {
            foreach (var child in children)
            {
                FillChildren(child);
                chat.Children.Add(child);
            }
        }
    }
}
