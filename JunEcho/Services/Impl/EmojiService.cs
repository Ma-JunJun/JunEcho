using CommonModel.Entities;

using SqlClient;
using SqlClient.Entity;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 从 Sources 表读取 type = "Emoji" 的记录，按 p_id 构建 EmojiItemGroup + EmojiItem 树。
    /// </summary>
    public class EmojiService : IEmojiService
    {
        private readonly SqliteHelper _db;

        public EmojiService(SqliteHelper db)
        {
            _db = db;
        }

        public async Task<List<EmojiItemGroup>> LoadGroupsAsync()
        {
            // 读取所有 type = "Emoji" 的记录
            var rows = await Task.Run(() => _db.GetAllSources()
                .Where(s => string.Equals(s.Type, "Emoji", StringComparison.OrdinalIgnoreCase))
                .ToList());

            // 分离：组（无 p_id）和子项（有 p_id）
            var groups = rows
                .Where(r => string.IsNullOrEmpty(r.PId))
                .OrderBy(r => r.Order ?? int.MaxValue)
                .ToList();

            var items = rows
                .Where(r => !string.IsNullOrEmpty(r.PId))
                .OrderBy(r => r.Order ?? int.MaxValue)
                .ToList();

            // 按 p_id 分组子项
            var itemsByParent = items.GroupBy(i => i.PId!).ToDictionary(g => g.Key, g => g.ToList());

            // 构建 EmojiItemGroup 列表
            var result = new List<EmojiItemGroup>();
            foreach (var g in groups)
            {
                var group = new EmojiItemGroup
                {
                    Id = g.Id,
                    Group = g.Group,
                    Type = g.Type,
                    Order = g.Order,
                    Tags = g.Tags
                };

                if (itemsByParent.TryGetValue(g.Id, out var children))
                {
                    foreach (var c in children)
                    {
                        group.Children.Add(new EmojiItem
                        {
                            Id = c.Id,
                            PId = c.PId,
                            Type = c.Type,
                            Source = c.Source,
                            Order = c.Order,
                            Tags = c.Tags
                        });
                    }
                }

                result.Add(group);
            }

            return result;
        }
    }
}