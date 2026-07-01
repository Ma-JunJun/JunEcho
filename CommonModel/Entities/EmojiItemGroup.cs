using System.Collections.ObjectModel;

namespace CommonModel.Entities
{
    /// <summary>
    /// A single emoji item inside a group.
    /// </summary>
    public class EmojiItem
    {
        public string? ParentId { get; set; }
        public string? Source { get; set; }
        public string ? Tags { get; set; }
        public int? Order { get; set; }
    }

    /// <summary>
    /// A named group of emoji items (e.g. "丸子妹" group).
    /// Implements IGrouping-like structure for CollectionViewSource.
    /// </summary>
    public class EmojiItemGroup
    {
        public string? Id { get; set; }
        public string? Title { get; set; }
        public int? Order { get; set; }

        public string ? Tags { get; set; }
        public ObservableCollection<EmojiItem> Children { get; set; } = [];
    }
}

