using CommonModel.Entities;

using SqlClient;
using SqlClient.Entity;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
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
            await Task.Run(() =>
            {
                var childIds = _db.GetSourcesByPId(groupId).Select(s => s.Id).ToList();
                DeleteRowsAndFiles(childIds);
                _db.DeleteSource(groupId);
            });
        }

        public async Task UpdateItemTagsAsync(string itemId, string tags)
        {
            await Task.Run(() => _db.UpdateSourceTags(itemId, tags));
        }

        public async Task DeleteItemAsync(string itemId)
        {
            await Task.Run(() => DeleteRowsAndFiles([itemId]));
        }

        /// <summary>
        /// 删除数据库记录，并清理不再被任何记录引用的原图与缩略图缓存。
        /// 文件缺失或删除失败时静默跳过，不影响其余记录与文件。
        /// </summary>
        private void DeleteRowsAndFiles(IReadOnlyList<string> ids)
        {
            if (ids.Count == 0)
            {
                return;
            }

            var idSet = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
            var all = _db.GetAllSources();
            var deleting = all.Where(s => idSet.Contains(s.Id)).ToList();
            var survivors = all.Where(s => !idSet.Contains(s.Id)).ToList();

            // 仍被其他记录引用的文件（原图 + 由其派生的缩略图）不删
            var survivorFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in survivors)
            {
                CollectFiles(survivorFiles, row.Source);
            }

            foreach (var id in ids)
            {
                _db.DeleteSource(id);
            }

            foreach (var row in deleting)
            {
                var files = new List<string>();
                CollectFiles(files, row.Source);
                foreach (var file in files)
                {
                    if (!survivorFiles.Contains(file))
                    {
                        TryDeleteFile(file);
                    }
                }
            }
        }

        /// <summary>收集一个 Source 对应的原图路径与缩略图缓存路径。</summary>
        private static void CollectFiles(ICollection<string> target, string? source)
        {
            if (string.IsNullOrWhiteSpace(source) || !Path.IsPathRooted(source))
            {
                return;
            }

            try
            {
                var original = Path.GetFullPath(source);
                target.Add(original);
                target.Add(GetCachePath(original));
            }
            catch
            {
                // 非法路径直接忽略
            }
        }

        /// <summary>与 EmojiItem.CacheSource 的推导规则保持一致：Cache 目录下同名 .jpg。</summary>
        private static string GetCachePath(string sourcePath)
        {
            var fileName = Path.GetFileNameWithoutExtension(Path.GetFileName(sourcePath)) + ".jpg";
            return Path.GetFullPath(Path.Combine(CommonModel.Common.AppDataPaths.Emoji, "Cache", fileName));
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // 文件被占用或已手动删除，忽略
            }
        }
    }
}