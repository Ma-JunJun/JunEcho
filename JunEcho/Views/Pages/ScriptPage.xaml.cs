using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.ViewModel.Pages;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;

using Windows.Foundation;
using Windows.Foundation.Collections;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace JunEcho.Views.Pages
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class ScriptPage : Page
    {
        private readonly ScriptPageVM _ = new();

        public ScriptPage()
        {
            InitializeComponent();

            var rootChats = _.GetRootChats();
            if (rootChats.Count == 0) return;

            // 1. 所有根节点显示（第一棵展开，其余折叠）
            foreach (var chat in rootChats)
                treeView.RootNodes.Add(new TreeViewNode { Content = chat.CContent });

            // 2. 第一棵树同步展开完整子树
            _.FillSubtreeSync(treeView.RootNodes[0], rootChats[0]);

            // 3. 其余树后台逐步加载
            if (rootChats.Count > 1)
#pragma warning disable CS4014
                LoadRemainingAsync();
#pragma warning restore CS4014
        }

        private async System.Threading.Tasks.Task LoadRemainingAsync()
        {
            var chatTree = await _.BuildFullTreeAsync();
            DispatcherQueue.TryEnqueue(() =>
            {
                for (int i = 1; i < chatTree.Count && i < treeView.RootNodes.Count; i++)
                {
                    foreach (var child in chatTree[i].Children)
                        treeView.RootNodes[i].Children.Add(ScriptPageVM.ToTreeViewNode(child));
                }
            });
        }

        private void ScriptNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            _.SelectdItem = (NavigationItem)args.SelectedItem;
        }

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if(treeView.SelectedNode.Children.Count == 0)
            {
                //用户点击了最后一个子文本，可以发送键了
                _.TrSelectdItem = (TreeViewNode)treeView.SelectedNode;
            }
        }
    }
}
