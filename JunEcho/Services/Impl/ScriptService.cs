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
                // BFS: collect all descendant chat IDs across all levels
                var allChatIds = new List<string>();
                var queue = new System.Collections.Generic.Queue<string>();
                queue.Enqueue(scriptId);

                while (queue.Count > 0)
                {
                    var parentId = queue.Dequeue();
                    foreach (var child in _sql.GetChatsByParent(parentId))
                    {
                        allChatIds.Add(child.CId);
                        queue.Enqueue(child.CId);
                    }
                }

                // Delete all chats bottom-up
                foreach (var id in allChatIds)
                    _sql.DeleteChat(id);

                _sql.SoftDeleteScriptTitle(scriptId);
            });
        }

        public async Task SoftDeleteScriptTitleAsync(string scriptId)
        {
            await Task.Run(() => _sql.SoftDeleteScriptTitle(scriptId));
        }
    }
}




