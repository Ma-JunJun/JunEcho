using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.ViewModel.Pages;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

using SqlClient.Entity;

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

            // 第一棵树同步填充 Children，其余留空
            foreach (var chat in rootChats)
                _.RootChats.Add(chat);
            _.FillChildrenSync(rootChats[0]);

            // 其余树后台加载
            if (rootChats.Count > 1)
#pragma warning disable CS4014
                LoadRemainingAsync(rootChats);
#pragma warning restore CS4014
        }

        private async System.Threading.Tasks.Task LoadRemainingAsync(List<Chat> rootChats)
        {
            var fullTree = await _.BuildFullTreeAsync();
            DispatcherQueue.TryEnqueue(() =>
            {
                for (int i = 1; i < fullTree.Count && i < rootChats.Count; i++)
                {
                    rootChats[i].Children.Clear();
                    foreach (var child in fullTree[i].Children)
                        rootChats[i].Children.Add(child);
                }
            });
        }

        private void ScriptNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            _.SelectdItem = (NavigationItem)args.SelectedItem;
        }

        private void treeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
        {
            if (args.AddedItems.FirstOrDefault() is Chat chat)
            {
                _.TrSelectdItem = (TreeViewNode)sender.SelectedNode;
                // chat.CId / chat.CContent / chat.CParent 可直接使用
            }
        }
    }
}
