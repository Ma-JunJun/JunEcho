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
#pragma warning disable CS4014
            LoadTreeAsync();
#pragma warning restore CS4014
        }

        private async System.Threading.Tasks.Task LoadTreeAsync()
        {
            var chatTree = await _.BuildFullTreeAsync();
            foreach (var chatNode in chatTree)
                treeView.RootNodes.Add(ScriptPageVM.ToTreeViewNode(chatNode));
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
