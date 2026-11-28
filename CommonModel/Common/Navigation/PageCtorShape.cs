using System;
using System.Collections.Generic;
using System.Reflection;

namespace CommonModel.Common.Navigation
{
    /// <summary>页面构造形状：决定工厂走旧式无参构造还是新式 VM 注入。</summary>
    public enum PageCtorShapeKind
    {
        /// <summary>无法安全创建：构造数量、参数或依赖不满足规则。</summary>
        Invalid = 0,

        /// <summary>旧式页面：唯一 public 无参构造，ViewModel 由页面自己获取。</summary>
        Legacy = 1,

        /// <summary>新式页面：唯一 public 构造，恰好一个参数精确匹配登记 ViewModel。</summary>
        ViewModelInjected = 2,
    }

    /// <summary>
    /// 页面构造形状判定（纯反射，不实例化页面、不依赖容器实现）。
    /// <para>
    /// 判定口径与 <see cref="PageRegistrationRules"/> 的构造参数规则一致：
    /// 恰好一个 public 构造；VM 参数必须**类型精确等于**登记类型；
    /// 其余参数必须是可解析服务或带默认值。
    /// </para>
    /// <para>本类型只回答“怎么建”；页面基类、接口与登记完整性由 <c>PageRegistrar</c> 负责。</para>
    /// </summary>
    public sealed class PageCtorShape
    {
        private static readonly IReadOnlyList<string> NoViolations = Array.Empty<string>();

        private PageCtorShape(
            PageCtorShapeKind kind,
            Type pageType,
            Type viewModelType,
            ConstructorInfo? constructor,
            int viewModelParameterIndex,
            IReadOnlyList<string> violations)
        {
            Kind = kind;
            PageType = pageType;
            ViewModelType = viewModelType;
            Constructor = constructor;
            ViewModelParameterIndex = viewModelParameterIndex;
            Violations = violations;
        }

        /// <summary>形状类别。</summary>
        public PageCtorShapeKind Kind { get; }

        /// <summary>页面类型。</summary>
        public Type PageType { get; }

        /// <summary>页面登记的 ViewModel 类型。</summary>
        public Type ViewModelType { get; }

        /// <summary>唯一 public 构造；无 public 构造时为 null。</summary>
        public ConstructorInfo? Constructor { get; }

        /// <summary>VM 参数在构造参数中的位置；无 VM 参数时为 -1。</summary>
        public int ViewModelParameterIndex { get; }

        /// <summary>判定为 <see cref="PageCtorShapeKind.Invalid"/> 时的全部原因。</summary>
        public IReadOnlyList<string> Violations { get; }

        /// <summary>是否为旧式无参构造页面。</summary>
        public bool IsLegacy => Kind == PageCtorShapeKind.Legacy;

        /// <summary>是否为构造注入 ViewModel 的新式页面。</summary>
        public bool IsViewModelInjected => Kind == PageCtorShapeKind.ViewModelInjected;

        /// <summary>是否无法安全创建。</summary>
        public bool IsInvalid => Kind == PageCtorShapeKind.Invalid;

        /// <summary>判定页面构造形状。</summary>
        /// <param name="pageType">页面类型。</param>
        /// <param name="viewModelType">页面登记的 ViewModel 类型。</param>
        /// <param name="isService">容器能否解析给定类型；为真表示可作为构造参数注入。</param>
        public static PageCtorShape Resolve(Type pageType, Type viewModelType, Func<Type, bool> isService)
        {
            ArgumentNullException.ThrowIfNull(pageType);
            ArgumentNullException.ThrowIfNull(viewModelType);
            ArgumentNullException.ThrowIfNull(isService);

            var constructors = pageType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            if (constructors.Length != 1)
            {
                return Invalid(
                    pageType,
                    viewModelType,
                    null,
                    new[]
                    {
                        $"页面类型 {pageType.Name} 必须恰好有一个 public 构造，实际 {constructors.Length} 个。",
                    });
            }

            var constructor = constructors[0];
            var parameters = constructor.GetParameters();
            if (parameters.Length == 0)
            {
                return new PageCtorShape(
                    PageCtorShapeKind.Legacy,
                    pageType,
                    viewModelType,
                    constructor,
                    -1,
                    NoViolations);
            }

            var violations = new List<string>();
            var viewModelParameterIndex = -1;
            var viewModelParameters = 0;

            for (var index = 0; index < parameters.Length; index++)
            {
                var parameter = parameters[index];
                var parameterType = parameter.ParameterType;

                if (parameterType == viewModelType)
                {
                    viewModelParameters++;
                    if (viewModelParameterIndex < 0)
                    {
                        viewModelParameterIndex = index;
                    }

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

            if (violations.Count > 0)
            {
                return Invalid(pageType, viewModelType, constructor, violations);
            }

            return new PageCtorShape(
                PageCtorShapeKind.ViewModelInjected,
                pageType,
                viewModelType,
                constructor,
                viewModelParameterIndex,
                NoViolations);
        }

        private static PageCtorShape Invalid(
            Type pageType,
            Type viewModelType,
            ConstructorInfo? constructor,
            IReadOnlyList<string> violations)
            => new(PageCtorShapeKind.Invalid, pageType, viewModelType, constructor, -1, violations);
    }
}
