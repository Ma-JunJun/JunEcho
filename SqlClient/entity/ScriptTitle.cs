namespace SqlClient.Entity
{
    /// <summary>
    /// 对应 ScriptTitle 表的实体。
    /// </summary>
    public class ScriptTitle
    {
        /// <summary>p_id   — 脚本唯一标识</summary>
        public string PId { get; set; } = string.Empty;

        /// <summary>p_type — 脚本类型</summary>
        public string PType { get; set; } = string.Empty;

        /// <summary>p_displayname — 显示名称</summary>
        public string PDisplayName { get; set; } = string.Empty;

        /// <summary>P_iconPath — 图标路径</summary>
        public string PIconPath { get; set; } = string.Empty;

        /// <summary>p_show — 是否显示（0/1）</summary>
        public int PShow { get; set; }

        /// <summary>p_del  — 是否已删除（可空）</summary>
        public int? PDel { get; set; }
    }
}
