using CommonModel.Common.Navigation;

using Microsoft.UI.Xaml.Controls;

using System;
using System.Collections.Generic;

namespace JunEcho.Navigation
{
    /// <summary>
    /// 页面登记校验：把 <see cref="PageCatalog"/> 的每个条目同时交给构造形状判定与
    /// <see cref="PageRegistrationRules"/>，任何一项不合法即抛异常。
    /// <para>S3a 只提供校验能力，<b>不得有任何调用点</b>；启动期仍只调用
    /// <see cref="PageCatalog.Validate"/>。legacy 页面在 b2 迁移完成前允许跳过完整规则。</para>
    /// </summary>
    public static class PageRegistrar
    {
        /// <summary>校验全部登记页面。</summary>
        /// <param name="isService">容器能否解析给定类型。</param>
        public static void Validate(Func<Type, bool> isService)
        {
            ArgumentNullException.ThrowIfNull(isService);

            var violations = new List<string>();

            foreach (var descriptor in PageCatalog.All)
            {
                var plan = PageFactoryPlan.Create(descriptor.PageType, descriptor.ViewModelType, isService);
                if (plan.IsInvalid)
                {
                    foreach (var violation in plan.Violations)
                    {
                        violations.Add($"PageTag.{descriptor.Tag}：{violation}");
                    }

                    continue;
                }

                // legacy 页面在 b2 迁完表情/设置之前允许存在；届时这里改为直接判违规。
                if (!plan.IsViewModelInjected)
                {
                    continue;
                }

                foreach (var violation in PageRegistrationRules.Validate(
                    descriptor.PageType,
                    descriptor.ViewModelType,
                    typeof(Page),
                    isService))
                {
                    violations.Add($"PageTag.{descriptor.Tag}：{violation}");
                }
            }

            if (violations.Count > 0)
            {
                throw new InvalidOperationException(
                    "页面登记校验失败：" + Environment.NewLine + string.Join(Environment.NewLine, violations));
            }
        }
    }
}
