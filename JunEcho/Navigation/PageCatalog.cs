using CommonModel.Common.Enums;
using CommonModel.Entities.Navigation;

using JunEcho.Views.Base;
using JunEcho.Views.Pages;
using JunEcho.ViewModel.Pages;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;
using System.Linq;

namespace JunEcho.Navigation
{
    /// <summary>
    /// 页面登记表：只有这里一张显式清单。
    /// <para>导航项、标题、图标、路由、主题作用域全部由这份清单派生，其他位置不得再写页面字面量。</para>
    /// <para>静态构造时调用 <see cref="Validate"/>，登记不合法立即抛异常，不允许带着缺登记运行。</para>
    /// </summary>
    public static class PageCatalog
    {
        private static readonly IReadOnlyList<PageDescriptor> _all;
        private static readonly IReadOnlyDictionary<PageTag, PageDescriptor> _byTag;

        static PageCatalog()
        {
            // 公共层身份先自检：PageTag 成员上的 PageIdAttribute 必须齐备且唯一。
            PageIds.Validate();

            _all = new PageDescriptor[]
            {
                new(PageTag.CUSTOM, "Nav_Script", NavigationIcon.Message, typeof(ScriptPage), typeof(ScriptPageVM), PageSlot.Content, 10),
                new(PageTag.EMOJI, "Nav_Emoji", NavigationIcon.Emoji, typeof(EmojiPage), typeof(EmojiPageVM), PageSlot.Content, 20),

                // Hidden：继续使用 NavigationView 内置齿轮项，这里只登记路由与类型；
                // 图标不参与渲染，取枚举默认值占位（如需真实图标，由图标枚举的 owner 决定是否扩成员）。
                new(PageTag.SETTINGS, "Nav_Settings", default, typeof(SettingsPage), typeof(SettingsPageVM), PageSlot.Hidden, 90),
            };

            Validate();

            _byTag = _all.ToDictionary(d => d.Tag);
            NavigationItems = _all
                .Where(d => d.Slot != PageSlot.Hidden)
                .OrderBy(d => d.Order)
                .ToArray();
        }

        /// <summary>全部页面登记，顺序即清单书写顺序。</summary>
        public static IReadOnlyList<PageDescriptor> All => _all;

        /// <summary>需要出现在导航栏的项（Content + Footer），按 <see cref="PageDescriptor.Order"/> 升序。</summary>
        public static IReadOnlyList<PageDescriptor> NavigationItems { get; }

        /// <summary>按枚举取登记；未登记抛 <see cref="InvalidOperationException"/>。</summary>
        public static PageDescriptor Get(PageTag tag)
        {
            if (_byTag.TryGetValue(tag, out var descriptor))
                return descriptor;

            throw new InvalidOperationException($"PageTag.{tag} 未在 PageCatalog 登记。");
        }

        /// <summary>按路由 id 取登记；支持旧别名、忽略大小写与首尾空白，未登记返回 false。</summary>
        public static bool TryGet(string? routeId, out PageDescriptor descriptor)
        {
            descriptor = null!;
            return PageIds.TryParse(routeId, out var tag) && _byTag.TryGetValue(tag, out descriptor);
        }

        /// <summary>启动期校验；任一项不合法直接抛，不做静默修正。</summary>
        public static void Validate()
        {
            ValidateEveryTagRegisteredExactlyOnce();
            ValidateRouteIdsAreUnique();
            ValidateTitlesAreNotEmpty();
            ValidatePageTypes();
            ValidateOrdersAreUniqueWithinSlot();
        }

        private static void ValidateEveryTagRegisteredExactlyOnce()
        {
            var seen = new Dictionary<PageTag, int>();
            foreach (var descriptor in _all)
            {
                seen[descriptor.Tag] = seen.TryGetValue(descriptor.Tag, out var count) ? count + 1 : 1;
            }

            foreach (var tag in Enum.GetValues<PageTag>())
            {
                if (!seen.TryGetValue(tag, out var count))
                    throw new InvalidOperationException($"PageTag.{tag} 没有登记，请补到 PageCatalog。");

                if (count != 1)
                    throw new InvalidOperationException($"PageTag.{tag} 在 PageCatalog 中登记了 {count} 次，必须恰好一次。");
            }

            foreach (var tag in seen.Keys)
            {
                if (!Enum.IsDefined(tag))
                    throw new InvalidOperationException($"PageCatalog 含未定义的 PageTag 值 {(int)tag}。");
            }
        }

        private static void ValidateRouteIdsAreUnique()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var descriptor in _all)
            {
                if (!seen.Add(descriptor.RouteId))
                    throw new InvalidOperationException($"页面路由 id '{descriptor.RouteId}' 重复。");
            }
        }

        private static void ValidateTitlesAreNotEmpty()
        {
            foreach (var descriptor in _all)
            {
                if (string.IsNullOrWhiteSpace(descriptor.TitleKey))
                    throw new InvalidOperationException($"PageTag.{descriptor.Tag} 的标题资源 key 为空。");
            }
        }

        private static void ValidatePageTypes()
        {
            foreach (var descriptor in _all)
            {
                var pageType = descriptor.PageType;
                if (pageType is null)
                    throw new InvalidOperationException($"PageTag.{descriptor.Tag} 没有指定页面类型。");

                if (!typeof(Page).IsAssignableFrom(pageType))
                    throw new InvalidOperationException($"PageTag.{descriptor.Tag} 的页面类型 {pageType.Name} 不是 Page 的子类。");

                if (pageType.IsAbstract)
                    throw new InvalidOperationException($"PageTag.{descriptor.Tag} 的页面类型 {pageType.Name} 是抽象类。");

                if (descriptor.ViewModelType is null)
                    throw new InvalidOperationException($"PageTag.{descriptor.Tag} 没有指定 ViewModel 类型。");
            }
        }

        private static void ValidateOrdersAreUniqueWithinSlot()
        {
            foreach (var group in _all.GroupBy(d => d.Slot))
            {
                var duplicated = group.GroupBy(d => d.Order).FirstOrDefault(g => g.Count() > 1);
                if (duplicated is not null)
                    throw new InvalidOperationException(
                        $"Slot {group.Key} 内 Order={duplicated.Key} 重复：" +
                        string.Join("、", duplicated.Select(d => $"PageTag.{d.Tag}")));
            }
        }
    }
}
