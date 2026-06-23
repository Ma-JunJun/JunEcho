using CommunityToolkit.Mvvm.ComponentModel;

using JunEcho.Model.Entities;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

using System.Collections.ObjectModel;

namespace JunEcho.ViewModel.Pages
{
    internal partial class EmojiPageVM : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<EmojiItemGroup> _itemGroups = [];

        /// <summary>
        /// Grouped view for SemanticZoom. Source is set to ItemGroups so the
        /// GridView sees one group per EmojiItemGroup, with Children as items.
        /// </summary>
        public CollectionViewSource GroupedView { get; }

        public EmojiPageVM()
        {
            GroupedView = new CollectionViewSource
            {
                IsSourceGrouped = true,
                ItemsPath = new PropertyPath(nameof(EmojiItemGroup.Children)),
            };

            _itemGroups.Add(new EmojiItemGroup
            {
                Id = "1001",
                Title = "丸子妹",
                Children =
                {
                    new EmojiItem { ParentId = "1001", Source = "ms-appx:///Assets/丸子妹.gif" },
                    new EmojiItem { ParentId = "1001", Source = "ms-appx:///Assets/丸子妹.gif" },
                    new EmojiItem { ParentId = "1001", Source = "ms-appx:///Assets/丸子妹.gif" },
                    new EmojiItem { ParentId = "1001", Source = "ms-appx:///Assets/丸子妹.gif" },
                }
            });

            _itemGroups.Add(new EmojiItemGroup
            {
                Id = "1002",
                Title = "熊猫人",
                Children =
                {
                    new EmojiItem { ParentId = "1002", Source = "ms-appx:///Assets/丸子妹.gif" },
                    new EmojiItem { ParentId = "1002", Source = "ms-appx:///Assets/丸子妹.gif" },
                    new EmojiItem { ParentId = "1002", Source = "ms-appx:///Assets/丸子妹.gif" },
                }
            });

            _itemGroups.Add(new EmojiItemGroup
            {
                Id = "1003",
                Title = "滑稽",
                Children =
                {
                    new EmojiItem { ParentId = "1003", Source = "ms-appx:///Assets/丸子妹.gif" },
                    new EmojiItem { ParentId = "1003", Source = "ms-appx:///Assets/丸子妹.gif" },
                }
            });

            GroupedView.Source = _itemGroups;
        }
    }
}

