using JunEcho.Services;

using SqlClient;
using SqlClient.Entity;

using System.Collections.Generic;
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
            return _sql.GetAllScriptTitles();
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
            await Task.Run(() => _sql.UpdateChatParent(childId, newParentId));
        }

        public async Task DeleteChatAsync(string chatId)
        {
            await Task.Run(() => _sql.DeleteChat(chatId));
        }

        public async Task InsertChatAsync(Chat chat)
        {
            await Task.Run(() => _sql.InsertChat(chat));
        }

        public async Task DeleteScriptTitleAsync(string scriptId)
        {
            await Task.Run(() =>
            {
                _sql.DeleteChatsByParent(scriptId);
                _sql.SoftDeleteScriptTitle(scriptId);
            });
        }
    }
}
