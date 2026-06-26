using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SqlClient.Entity
{
    /// <summary>
    /// 对应 Chat 表的实体。
    /// </summary>
    public class Chat : INotifyPropertyChanged
    {
        private string _cParent = string.Empty;

        /// <summary>c_parent  — 父脚本 ID（外键 → ScriptTitle.p_id）</summary>
        public string CParent
        {
            get => _cParent;
            set { if (_cParent != value) { _cParent = value; OnPropertyChanged(); } }
        }

        /// <summary>c_id      — 对话唯一标识</summary>
        public string CId { get; set; } = string.Empty;

        private string _cContent = string.Empty;

        /// <summary>c_content — 对话内容</summary>
        public string CContent
        {
            get => _cContent;
            set { if (_cContent != value) { _cContent = value; OnPropertyChanged(); } }
        }

        private List<Chat> _children = [];
        /// <summary>子节点（非持久化，由树构建时填充）</summary>
        public List<Chat> Children
        {
            get => _children;
            set => _children = value;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public void NotifyChildrenChanged()
        {
            _children = new List<Chat>(_children);
            OnPropertyChanged(nameof(Children));
        }

        public override string ToString()
        {
            return $"{CParent}   {CId}       {CContent}";
        }
    }
}
