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
    /// 后台异步加载完整 Chat 树（仅查询数据库，不创建 UI 对象）。
    /// </summary>
    public async Task<List<ChatTreeNode>> BuildFullTreeAsync()
    {
        return await Task.Run(() =>
        {
            var roots = new List<ChatTreeNode>();
            var scripts = _scriptService.GetScripts(selectdItem.tagName);
            if (scripts != null)
            {
                foreach (var chat in scripts)
                {
                    roots.Add(BuildChatTree(chat));
                }
            }
            return roots;
        });
    }

    /// <summary>
    /// 同步递归填充子树 —— 仅用于首棵树的即时展开（UI 线程）。
    /// </summary>
    public void FillSubtreeSync(TreeViewNode node, Chat chat)
    {
        var children = _scriptService.GetScripts(chat.CId);
        if (children != null)
        {
            foreach (var child in children)
            {
                var childNode = new TreeViewNode { Content = child.CContent, IsExpanded = true };
                node.Children.Add(childNode);
                FillSubtreeSync(childNode, child);
            }
        }
    }

    /// <summary>
    /// 同步获取根级 Chat 列表（立即显示用）。
    /// </summary>
    public List<Chat> GetRootChats()
    {
        return _scriptService.GetScripts(selectdItem.tagName) ?? [];
    }

    /// <summary>
    /// 在 UI 线程上，将 Chat 树转换为 TreeViewNode 树。
    /// </summary>
    public static TreeViewNode ToTreeViewNode(ChatTreeNode chatNode)
    {
        var node = new TreeViewNode { Content = chatNode.chat.CContent};
        foreach (var child in chatNode.Children)
            node.Children.Add(ToTreeViewNode(child));
        return node;
    }

    private ChatTreeNode BuildChatTree(Chat chat)
    {
        var node = new ChatTreeNode { chat = chat };
        var children = _scriptService.GetScripts(chat.CId);
        if (children != null)
        {
            foreach (var child in children)
                node.Children.Add(BuildChatTree(child));
        }
        return node;
    }

    public class ChatTreeNode
    {
        public Chat chat { get; set; }
        public List<ChatTreeNode> Children { get; set; } = [];
    }
}
