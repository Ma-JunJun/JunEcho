using SqlClient.Entity;

using System.Collections.Generic;
using System.Threading.Tasks;

namespace JunEcho.Services
{
    public interface IScriptService
    {
        IReadOnlyList<ScriptTitle> GetTitles();
        IReadOnlyList<Chat> GetChatsByParent(string parentId);
        IReadOnlyList<Chat> GetAllChats();
        Task UpdateChatParentAsync(string childId, string newParentId);
        Task DeleteChatAsync(string chatId);
        Task DeleteChatsAsync(IEnumerable<string> chatIds);
        Task InsertChatAsync(Chat chat);
        Task UpdateChatContentAsync(string chatId, string newContent);
        Task DeleteScriptTitleAsync(string scriptId);
        Task SoftDeleteScriptTitleAsync(string scriptId);
        Task InsertScriptTitleAsync(ScriptTitle title);
        Task UpdateScriptTitleAsync(ScriptTitle title);
    }
}
