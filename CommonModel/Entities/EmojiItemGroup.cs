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
        private string _id = string.Empty;
        /// <summary>全表唯一标识</summary>
        public string Id
        {
            get => _id;
            set { if (_id != value) { _id = value; OnPropertyChanged(); } }
        }

        private string? _pId;
        /// <summary>所属组的 id（对应 Sources.p_id）</summary>
        public string? PId
        {
            get => _pId;
            set { if (_pId != value) { _pId = value; OnPropertyChanged(); } }
        }

        private string? _type;
        /// <summary>资源类型，例如 Emoji</summary>
        public string? Type
        {
            get => _type;
            set { if (_type != value) { _type = value; OnPropertyChanged(); } }
        }

        private string? _source;
        /// <summary>图片路径/URI</summary>
        public string? Source
        {
            get => _source;
            set { if (_source != value) { _source = value; OnPropertyChanged(); } }
        }

        private int? _order;
        /// <summary>组内排序序号</summary>
        public int? Order
        {
            get => _order;
            set { if (_order != value) { _order = value; OnPropertyChanged(); } }
        }

        private string? _tags;
        /// <summary>标签（预留字段，供 XAML 绑定）</summary>
        public string? Tags
        {
            get => _tags;
            set { if (_tags != value) { _tags = value; OnPropertyChanged(); } }
        }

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
        private string _id = string.Empty;
        /// <summary>全表唯一标识</summary>
        public string Id
        {
            get => _id;
            set { if (_id != value) { _id = value; OnPropertyChanged(); } }
        }

        private string? _group;
        /// <summary>分组名称（对应 Sources.group 列）</summary>
        public string? Group
        {
            get => _group;
            set { if (_group != value) { _group = value; OnPropertyChanged(); } }
        }

        private string? _type;
        /// <summary>资源类型，例如 Emoji</summary>
        public string? Type
        {
            get => _type;
            set { if (_type != value) { _type = value; OnPropertyChanged(); } }
        }

        private int? _order;
        /// <summary>组内排序序号</summary>
        public int? Order
        {
            get => _order;
            set { if (_order != value) { _order = value; OnPropertyChanged(); } }
        }

        private string? _tags;
        /// <summary>标签（预留字段，供 XAML 绑定）</summary>
        public string? Tags
        {
            get => _tags;
            set { if (_tags != value) { _tags = value; OnPropertyChanged(); } }
        }

        public ObservableCollection<EmojiItem> Children { get; set; } = [];

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}