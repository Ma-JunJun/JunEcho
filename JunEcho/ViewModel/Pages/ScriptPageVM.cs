using CommunityToolkit.Mvvm.ComponentModel;
using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Services;
using JunEcho.Model.Entities.Navigation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.ObjectModel;
using SqlClient.Entity;

using CommonModel.Common.Enums;
using System.Diagnostics;

namespace JunEcho.ViewModel.Pages;
partial class ScriptPageVM : ObservableObject
{
    private readonly ScriptService _scriptService = new();
    public ObservableCollection<NavigationItem> Titles { get; } = [];
    public ObservableCollection<TreeViewNode> Nodes { get; } = [];

    [ObservableProperty]
    NavigationItem selectdItem;
    [ObservableProperty]
    TreeViewNode trSelectdItem;

    public ScriptPageVM()
    {
        foreach (var item in _scriptService.GetTitles())
        {
            Titles.Add(new NavigationItem
            {
                navType = NavigationItemTypes.Content,
                displayName = item.PDisplayName,
                iconPath = Enum.Parse<Symbol>(item.PIconPath),
                tagName = item.PId
            });
        }

        selectdItem = Titles[0];

        foreach (var node in _scriptService.GetScripts(selectdItem.tagName))
        {
            Nodes.Add(RecurseChildren(node));
        }
    }

    // 递归函数：传入一个 Chat，返回构建好的 TreeViewNode
    private TreeViewNode RecurseChildren(Chat chat)
    {
        // 1. 创建当前节点
        var node = new TreeViewNode { Content = chat.CContent };

        // 2. 获取当前节点的所有直接子级（可能有 0 个、1 个或多个）
        var childChats = _scriptService.GetScripts(chat.CId);
        if (childChats != null)
        {
            // 3. 【核心】遍历每一个子级，无论多少个，都递归构建并添加到当前节点的下级
            foreach (var childChat in childChats)
            {
                Debug.WriteLine(childChat.ToString());
                var childNode = RecurseChildren(childChat);
                node.Children.Add(childNode);
            }
        }

        // 4. 返回组装好的当前节点（包含它的所有子孙后代）
        return node;
    }
}
