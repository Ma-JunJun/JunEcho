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

    private readonly Dictionary<TreeViewNode, Chat> _nodeMap = [];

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

        if (selectdItem !=null)
        {
            foreach (var chat in _scriptService.GetScripts(selectdItem.tagName))
            {
                var node = new TreeViewNode { Content = chat.CContent };
                _nodeMap[node] = chat;

                // 快速检查是否有子节点 → 有则加占位符显示展开箭头
                var children = _scriptService.GetScripts(chat.CId);
                if (children != null && children.Count > 0)
                {
                    node.IsExpanded = false;
                    node.Children.Add(new TreeViewNode { Content = "…" });
                }

                nodes.Add(node);
            }
        }
    }

    public async Task ExpandNodeAsync(TreeViewNode node)
    {
        if (node.Children.Count == 0)
            return;

        // 第一个子节点是占位符 → 触发加载
        if (node.Children[0].Content is string s && s == "…")
        {
            node.Children.Clear();

            if (_nodeMap.TryGetValue(node, out var chat))
            {
                var childChats = await Task.Run(() => _scriptService.GetScripts(chat.CId));
                if (childChats != null)
                {
                    foreach (var childChat in childChats)
                    {
                        var childNode = new TreeViewNode { Content = childChat.CContent };
                        _nodeMap[childNode] = childChat;

                        var grandChildren = _scriptService.GetScripts(childChat.CId);
                        if (grandChildren != null && grandChildren.Count > 0)
                        {
                            childNode.IsExpanded = false;
                            childNode.Children.Add(new TreeViewNode { Content = "…" });
                        }

                        node.Children.Add(childNode);
                    }
                }
            }
        }
    }
}
