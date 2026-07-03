using CommunityToolkit.Mvvm.ComponentModel;

using CommonModel.Entities;

using JunEcho.Services;

using Microsoft.UI.Xaml.Data;

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using System.Diagnostics;
using System.Timers;
using CommonModel.Utility;
using Microsoft.UI.Dispatching;
using System;

namespace JunEcho.ViewModel.Pages
{
    internal partial class EmojiPageVM : ObservableObject
    {
        private readonly IEmojiService _emojiService;

        [ObservableProperty]
        private ObservableCollection<EmojiItemGroup> _itemGroups = [];

        /// <summary>
        /// Grouped view for SemanticZoom. Source is set to ItemGroups so the
        /// GridView sees one group per EmojiItemGroup, with Children as items.
        /// </summary>

        public CollectionViewSource GroupedView { get; }

        public EmojiPageVM(IEmojiService emojiService)
        {
            _emojiService = emojiService;

            GroupedView = new CollectionViewSource
            {
                IsSourceGrouped = true,
                ItemsPath = new PropertyPath(nameof(EmojiItemGroup.Children)),
                Source = _itemGroups
            };
        }

        /// <summary>
        /// 从数据库异步加载 Emoji 分组数据，页面 Loaded 事件触发。
        /// </summary>
        public async Task LoadAsync()
        {
            var groups = await _emojiService.LoadGroupsAsync();

            // 重新连接 Source（Unloaded 时可能被置空）
            if (GroupedView.Source != ItemGroups)
            {
                GroupedView.Source = ItemGroups;
            }

            ItemGroups.Clear();
            foreach (var g in groups)
            {
                ItemGroups.Add(g);
            }
        }
    }
}