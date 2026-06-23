using CommunityToolkit.Mvvm.ComponentModel;

using JunEcho.Model.Entities;

using System.Collections.ObjectModel;

namespace JunEcho.ViewModel.Pages
{
    internal partial class EmojiPageVM : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<EmojiItemGroup> _itemGroups = [];

        public EmojiPageVM()
        {
            // Each group has a title and child emoji items.
            // The GridView uses CollectionViewSource with ItemsPath=Children
            // to flatten children into groups.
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
        }
    }
}
