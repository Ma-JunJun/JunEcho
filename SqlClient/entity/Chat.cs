namespace SqlClient.Entity
{
    /// <summary>
    /// 对应 Chat 表的实体。
    /// </summary>
    public class Chat
    {
        /// <summary>c_parent  — 父脚本 ID（外键 → ScriptTitle.p_id）</summary>
        public string CParent { get; set; } = string.Empty;

        /// <summary>c_id      — 对话唯一标识</summary>
        public string CId { get; set; } = string.Empty;

        /// <summary>c_content — 对话内容</summary>
        public string CContent { get; set; } = string.Empty;


        public override string ToString()
        {
            return $"{CParent}   {CId}       {CContent}";
        }
    }
}
