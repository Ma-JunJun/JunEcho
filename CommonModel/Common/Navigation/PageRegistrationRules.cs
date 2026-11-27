using System;
using System.Collections.Generic;
using System.Reflection;

namespace CommonModel.Common.Navigation
{
    /// <summary>
    /// 页面登记的纯校验规则：只做类型层面的判断，不实例化页面、不依赖容器实现。
    /// <para>返回全部违规项；空列表表示通过。调用方决定是启动失败还是只在测试中报告。</para>
    /// </summary>
    public static class PageRegistrationRules
    {
        /// <summary>校验一个页面登记项。</summary>
        /// <param name="pageType">页面类型。</param>
        /// <param name="viewModelType">页面 ViewModel 类型。</param>
        /// <param name="pageBaseType">页面基类（WinUI 侧传入 Page 类型，公共层不引用 UI）。</param>
        /// <param name="isService">容器能否解析给定类型；为真表示可作为构造参数注入。</param>
        public static IReadOnlyList<string> Validate(
            Type? pageType,
            Type? viewModelType,
            Type pageBaseType,
            Func<Type, bool> isService)
        {
            ArgumentNullException.ThrowIfNull(pageBaseType);
            ArgumentNullException.ThrowIfNull(isService);

            var violations = new List<string>();

            if (pageType is null)
            {
                violations.Add("页面类型为空。");
                return violations;
            }

            if (viewModelType is null)
            {
                violations.Add($"页面类型 {pageType.Name} 没有登记 ViewModel 类型。");
                return violations;
            }

            if (!pageType.IsPublic)
            {
                violations.Add($"页面类型 {pageType.Name} 必须是 public 类型。");
            }

            if (pageType.IsAbstract)
            {
                violations.Add($"页面类型 {pageType.Name} 不能是抽象类。");
            }

            if (!pageBaseType.IsAssignableFrom(pageType))
            {
                violations.Add($"页面类型 {pageType.Name} 不是 {pageBaseType.Name} 的子类。");
            }

            if (!typeof(IPageViewModelHost).IsAssignableFrom(pageType))
            {
                violations.Add($"页面类型 {pageType.Name} 必须实现 {nameof(IPageViewModelHost)}。");
            }

            if (!typeof(IDetachable).IsAssignableFrom(pageType))
            {
                violations.Add($"页面类型 {pageType.Name} 必须实现 {nameof(IDetachable)}（页级资源回收）。");
            }

            var constructors = pageType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            if (constructors.Length != 1)
            {
                violations.Add($"页面类型 {pageType.Name} 必须恰好有一个 public 构造，实际 {constructors.Length} 个。");
            }
            else
            {
                var parameters = constructors[0].GetParameters();

                var viewModelParameters = 0;
                foreach (var parameter in parameters)
                {
                    var parameterType = parameter.ParameterType;
                    if (parameterType == viewModelType)
                    {
                        viewModelParameters++;
                        continue;
                    }

                    if (isService(parameterType) || parameter.HasDefaultValue)
                    {
                        continue;
                    }

                    violations.Add(
                        $"页面类型 {pageType.Name} 的构造参数 '{parameter.Name}'（{parameterType.Name}）" +
                        "既不是登记 ViewModel、也不是可解析服务，且没有默认值。");
                }

                if (viewModelParameters != 1)
                {
                    violations.Add(
                        $"页面类型 {pageType.Name} 的构造必须恰好有一个可接收 {viewModelType.Name} 的参数，" +
                        $"实际 {viewModelParameters} 个。");
                }
            }

            if (!typeof(IDetachable).IsAssignableFrom(viewModelType))
            {
                violations.Add($"ViewModel 类型 {viewModelType.Name} 必须实现 {nameof(IDetachable)}。");
            }

            return violations;
        }
    }
}
