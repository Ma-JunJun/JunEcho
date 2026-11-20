using JunEcho.Services;

using SqlClient;
using SqlClient.Entity;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace JunEcho.Services.Impl
{
    internal class ScriptService : IScriptService
    {
        private readonly SqliteHelper _sql;

        public ScriptService(SqliteHelper sql)
        {
            _sql = sql;
        }

        public IReadOnlyList<ScriptTitle> GetTitles()
        {
            return _sql.GetVisibleScriptTitles();
        }

        public IReadOnlyList<Chat> GetChatsByParent(string parentId)
        {
            return _sql.GetChatsByParent(parentId);
        }

        public IReadOnlyList<Chat> GetAllChats()
        {
            return _sql.GetAllChats();
        }

        public async Task UpdateChatParentAsync(string childId, string newParentId)
        {
            var affected = await _sql.UpdateChatParentAsync(childId, newParentId);
            BumpIfAffected(affected);
        }

        public async Task DeleteChatAsync(string chatId)
        {
            var affected = await _sql.DeleteChatAsync(chatId);
            BumpIfAffected(affected);
        }

        public async Task DeleteChatsAsync(IEnumerable<string> chatIds)
        {
            var affected = await _sql.DeleteChatsByIdsAsync(chatIds);
            BumpIfAffected(affected);
        }

        public async Task InsertChatAsync(Chat chat)
        {
            var affected = await _sql.InsertChatAsync(chat);
            BumpIfAffected(affected);
        }

        public async Task UpdateChatContentAsync(string chatId, string newContent)
        {
            var affected = await _sql.UpdateChatContentAsync(chatId, newContent);
            BumpIfAffected(affected);
        }

        public async Task DeleteScriptTitleAsync(string scriptId)
        {
            // BFS traversal moved to VM; this convenience method delegates to primitives.
            var affected = await _sql.SoftDeleteScriptTitleAsync(scriptId);
            BumpIfAffected(affected);
        }

        public async Task SoftDeleteScriptTitleAsync(string scriptId)
        {
            var affected = await _sql.SoftDeleteScriptTitleAsync(scriptId);
            BumpIfAffected(affected);
        }

        public async Task InsertScriptTitleAsync(ScriptTitle title)
        {
            var affected = await _sql.InsertScriptTitleAsync(title);
            BumpIfAffected(affected);
        }

        public async Task UpdateScriptTitleAsync(ScriptTitle title)
        {
            var affected = await _sql.UpdateScriptTitleAsync(title);
            BumpIfAffected(affected);
        }

        /// <summary>只有实际改动到行才让检索索引失效，避免空操作触发全量重建。</summary>
        private static void BumpIfAffected(int affected)
        {
            if (affected > 0)
                ScriptSearchVersion.Bump();
        }
    }
}
