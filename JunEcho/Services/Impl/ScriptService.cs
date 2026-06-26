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
            await _sql.UpdateChatParentAsync(childId, newParentId);
        }

        public async Task DeleteChatAsync(string chatId)
        {
            await _sql.DeleteChatAsync(chatId);
        }

        public async Task DeleteChatsAsync(IEnumerable<string> chatIds)
        {
            await _sql.DeleteChatsByIdsAsync(chatIds);
        }

        public async Task InsertChatAsync(Chat chat)
        {
            await _sql.InsertChatAsync(chat);
        }

        public async Task UpdateChatContentAsync(string chatId, string newContent)
        {
            await _sql.UpdateChatContentAsync(chatId, newContent);
        }

        public async Task DeleteScriptTitleAsync(string scriptId)
        {
            // BFS traversal moved to VM; this convenience method delegates to primitives.
            await _sql.SoftDeleteScriptTitleAsync(scriptId);
        }

        public async Task SoftDeleteScriptTitleAsync(string scriptId)
        {
            await _sql.SoftDeleteScriptTitleAsync(scriptId);
        }

        public async Task InsertScriptTitleAsync(ScriptTitle title)
        {
            await _sql.InsertScriptTitleAsync(title);
        }

        public async Task UpdateScriptTitleAsync(ScriptTitle title)
        {
            await _sql.UpdateScriptTitleAsync(title);
        }
    }
}
