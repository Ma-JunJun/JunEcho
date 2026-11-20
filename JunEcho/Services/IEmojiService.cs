using CommonModel.Entities;

using System.Collections.Generic;
using System.Threading.Tasks;

namespace JunEcho.Services
{
    /// <summary>
    /// Emoji 页面的数据服务，从 Sources 表加载和管理 Emoji 分组及子项。
    /// </summary>
    public interface IEmojiService
    {
        /// <summary>
        /// 异步加载所有 Emoji 分组及其子项（type = "Emoji"，无 p_id 的为组，有 p_id 的为子项）。
        /// </summary>
        Task<List<EmojiItemGroup>> LoadGroupsAsync();

        /// <summary>
        /// 更新 Emoji 项的父级 ID（用于跨组拖动）。
        /// </summary>
        Task UpdateItemParentAsync(string itemId, string newParentId);

        /// <summary>
        /// 更新 Emoji 项的排序顺序。
        /// </summary>
        Task UpdateItemOrderAsync(string itemId, int newOrder);

        /// <summary>
        /// 插入新的 Emoji 项。
        /// </summary>
        Task InsertItemAsync(EmojiItem item);

        /// <summary>
        /// 插入新的 Emoji 分组。
        /// </summary>
        Task InsertGroupAsync(EmojiItemGroup group);

        /// <summary>
        /// 更新 Emoji 分组。
        /// </summary>
        Task UpdateGroupAsync(EmojiItemGroup group);

        /// <summary>
        /// 删除 Emoji 分组及其所有子项，并清理不再被引用的原图与缩略图缓存。
        /// </summary>
        Task DeleteGroupAsync(string groupId);

        /// <summary>
        /// 更新 Emoji 项的标签。
        /// </summary>
        Task UpdateItemTagsAsync(string itemId, string tags);

        /// <summary>
        /// 删除 Emoji 项，并清理不再被引用的原图与缩略图缓存。
        /// </summary>
        Task DeleteItemAsync(string itemId);
    }
}