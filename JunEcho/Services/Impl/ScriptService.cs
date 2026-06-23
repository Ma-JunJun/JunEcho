using CommonModel.Common.Enums;

using JunEcho.Model.Entities.Navigation.Impl;

using Microsoft.UI.Xaml;

using Microsoft.UI.Xaml.Controls;

using SqlClient;
using SqlClient.Entity;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JunEcho.Services.Impl
{
    internal class ScriptService
    {
        private SqliteHelper sql = new();
        public List<ScriptTitle> GetTitles()
        {
            return sql.GetAllScriptTitles();
        }

        public List<Chat> GetScripts(string parent)
        {
            return sql.GetChatsByParent(parent);
        }

        public List<Chat> GetAllChats()
        {
            return sql.GetAllChats();
        }

        /// <summary>异步更新 Chat 父级关系（拖放节点用）。</summary>
        public async Task UpdateChatParentAsync(string childId, string newParentId)
        {
            await Task.Run(() => sql.UpdateChatParent(childId, newParentId));
        }
    }
}

