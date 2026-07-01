using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CommonModel.Entities
{
    /// <summary>
    /// A single emoji item inside a group.
    /// </summary>
    public class EmojiItem : INotifyPropertyChanged
    {
        /// <summary>全表唯一标识</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>所属组的 id（对应 Sources.p_id）</summary>
        public string? PId { get; set; }

        /// <summary>资源类型，例如 Emoji</summary>
        public string? Type { get; set; }

        private string? _source;
        /// <summary>图片路径/URI</summary>
        public string? Source
        {
            get => _source;
            set { if (_source != value) { _source = value; OnPropertyChanged(); } }
        }

        /// <summary>组内排序序号</summary>
        public int? Order { get; set; }

        /// <summary>标签（预留字段，供 XAML 绑定）</summary>
        public string? Tags { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    /// <summary>
    /// A named group of emoji items (e.g. "丸子妹" group).
    /// Implements IGrouping-like structure for CollectionViewSource.
    /// </summary>
    public class EmojiItemGroup : INotifyPropertyChanged
    {
        /// <summary>全表唯一标识</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>分组名称（对应 Sources.group 列）</summary>
        public string? Group { get; set; }

        /// <summary>资源类型，例如 Emoji</summary>
        public string? Type { get; set; }

        /// <summary>组内排序序号</summary>
        public int? Order { get; set; }

        /// <summary>标签（预留字段，供 XAML 绑定）</summary>
        public string? Tags { get; set; }

        public ObservableCollection<EmojiItem> Children { get; set; } = [];

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}