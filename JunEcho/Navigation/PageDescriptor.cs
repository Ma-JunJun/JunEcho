using CommonModel.Common.Enums;
using CommonModel.Entities.Navigation;
using CommonModel.Theming;

using System;

namespace JunEcho.Navigation
{
    /// <summary>页面在导航中的归属。</summary>
    public enum PageSlot
    {
        /// <summary>主导航区。</summary>
        Content = 0,

        /// <summary>底部区。</summary>
        Footer = 1,

        /// <summary>只登记路由，不出现在导航栏（例如内置齿轮入口的设置页）。</summary>
        Hidden = 2,
    }

    /// <summary>
    /// 一个页面的全部静态元数据，是导航项、标题、图标、路由与主题作用域的唯一来源。
    /// <para><see cref="PageTag"/> 是跨程序集的身份；本类型只存在于 UI 模块，因此可以持有页面与 ViewModel 类型。</para>
    /// <para><see cref="TitleKey"/> 只保存资源 key，实际文案在页面/导航构造时解析，
    /// 避免静态构造器在语言覆盖生效前缓存文案。</para>
    /// </summary>
    public sealed record PageDescriptor(
        PageTag Tag,
        string TitleKey,
        NavigationIcon Icon,
        Type PageType,
        Type ViewModelType,
        PageSlot Slot = PageSlot.Content,
        int Order = 100)
    {
        /// <summary>稳定路由 id（含旧别名解析），由公共层 <see cref="PageIds"/> 提供。</summary>
        public string RouteId => PageIds.Get(Tag);

        /// <summary>页面级主题作用域键，例如 <c>page.script</c>。</summary>
        public string ThemeKey => ThemeKeys.Page(Tag);
    }
}
