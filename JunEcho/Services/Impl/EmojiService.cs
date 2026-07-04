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
    /// Loads type = "Emoji" rows from Sources table, builds EmojiItemGroup + EmojiItem tree by p_id.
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
            // Query only Emoji rows via indexed type column
            var rows = await Task.Run(() => _db.GetSourcesByType("Emoji"));

            // Split: groups (no p_id) and children (has p_id)
            var groups = rows
                .Where(r => string.IsNullOrEmpty(r.PId))
                .OrderBy(r => r.Order ?? int.MaxValue)
                .ToList();

            var items = rows
                .Where(r => !string.IsNullOrEmpty(r.PId))
                .OrderBy(r => r.Order ?? int.MaxValue)
                .ToList();

            // Group children by p_id
            var itemsByParent = items.GroupBy(i => i.PId!).ToDictionary(g => g.Key, g => g.ToList());

            // Build EmojiItemGroup list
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

        public async Task UpdateItemParentAsync(string itemId, string newParentId)
        {
            await Task.Run(() => _db.UpdateSourcePId(itemId, newParentId));
        }

        public async Task UpdateItemOrderAsync(string itemId, int newOrder)
        {
            await Task.Run(() => _db.UpdateSourceOrder(itemId, newOrder));
        }

        public async Task InsertItemAsync(EmojiItem item)
        {
            var source = new Sources
            {
                Id = item.Id,
                PId = item.PId,
                Type = item.Type,
                Source = item.Source,
                Order = item.Order,
                Tags = item.Tags
            };

            await Task.Run(() => _db.InsertSource(source));
        }

        public async Task InsertGroupAsync(EmojiItemGroup group)
        {
            var source = new Sources
            {
                Id = group.Id,
                Group = group.Group,
                Type = group.Type,
                Order = group.Order,
                Tags = group.Tags
            };

            await Task.Run(() => _db.InsertSource(source));
        }

        public async Task UpdateGroupAsync(EmojiItemGroup group)
        {
            await Task.Run(() => _db.UpdateSourceGroupAndTags(group.Id, group.Group, group.Tags));
        }

        public async Task DeleteGroupAsync(string groupId)
        {
            await Task.Run(() => _db.DeleteSourcesByPId(groupId));
            await Task.Run(() => _db.DeleteSource(groupId));
        }

        public async Task UpdateItemTagsAsync(string itemId, string tags)
        {
            await Task.Run(() => _db.UpdateSourceTags(itemId, tags));
        }

        public async Task DeleteItemAsync(string itemId)
        {
            await Task.Run(() => _db.DeleteSource(itemId));
        }
    }
}