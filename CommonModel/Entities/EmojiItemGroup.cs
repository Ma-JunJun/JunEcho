using CommonModel.Utility;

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

        private string? _cacheSource;
        private SynchronizationContext? _syncContext;
        /// <summary>
        /// 缓存路径（懒加载）：没有缓存时先返回空串，后台异步压缩完成后通知更新
        /// </summary>
        public string? CacheSource
        {
            get
            {
                // 如果已缓存且文件存在，直接返回
                if (!string.IsNullOrEmpty(_cacheSource) && File.Exists(_cacheSource))
                    return _cacheSource;

                // Source为空则无法缓存
                if (string.IsNullOrEmpty(Source))
                    return null;

                // 捕获UI线程的SynchronizationContext（首次访问时在UI线程）
                _syncContext ??= SynchronizationContext.Current;

                // 检查缓存目录
                var cacheDir = Path.Combine(CommonModel.Common.AppDataPaths.Emoji, "Cache");
                Directory.CreateDirectory(cacheDir);

                // 缓存文件名：原文件名（不含扩展名）+.jpg
                var fileName = Path.GetFileNameWithoutExtension(Path.GetFileName(Source)) + ".jpg";
                var cachePath = Path.Combine(cacheDir, fileName);

                // 如果缓存文件已存在，直接返回
                if (File.Exists(cachePath))
                {
                    _cacheSource = cachePath;
                    return _cacheSource;
                }

                // 没有缓存，先返回空串，后台异步压缩
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await ImageExtensions.ConvertToJpgAsync(Source, cachePath, 64, 64, 75);
                        _cacheSource = cachePath;
                        // 回到UI线程触发通知
                        _syncContext?.Post(_ => OnPropertyChanged(nameof(CacheSource)), null);
                    }
                    catch
                    {
                        _cacheSource = Source;
                        _syncContext?.Post(_ => OnPropertyChanged(nameof(CacheSource)), null);
                    }
                });

                // 先返回空串，不阻塞UI
                return string.Empty;
            }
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