namespace CommonModel.Common.Enums
{
    /// <summary>
    /// 页面身份。成员名不是持久化键；稳定 id 见成员上的 <see cref="PageIdAttribute"/>。
    /// <para>标题、图标、排序与页面类型属于 UI 层登记表，不放在这里。</para>
    /// </summary>
    public enum PageTag
    {
        /// <summary>话术页（历史成员名 CUSTOM；规范 id 为 script）。</summary>
        [PageId("script", "custom")]
        CUSTOM,

        /// <summary>表情页。</summary>
        [PageId("emoji")]
        EMOJI,

        /// <summary>设置页。</summary>
        [PageId("settings")]
        SETTINGS
    }
}
