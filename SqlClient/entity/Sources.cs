namespace SqlClient.Entity
{
    /// <summary>
    /// 对应 Sources 表的实体。存储文件源信息，按 group 分组，按 order 排序。
    /// </summary>
    public class Sources
    {
        /// <summary>id — 唯一标识</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>group — 分组标识</summary>
        public string? Group { get; set; }

        /// <summary>type — 类型</summary>
        public string? Type { get; set; }

        /// <summary>source — 文件路径</summary>
        public string? Source { get; set; }

        /// <summary>p_id — 关联 ID（与 id 性质相似）</summary>
        public string? PId { get; set; }

        /// <summary>order — 组内排序序号</summary>
        public int? Order { get; set; }

        /// <summary>tags — 注释/标签</summary>
        public string? Tags { get; set; }

        /// <summary>filetype — 文件类型</summary>
        public string? FileType { get; set; }
    }
}
