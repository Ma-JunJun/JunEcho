using System;
using System.Collections.Generic;
using System.Reflection;

namespace CommonModel.Common.Navigation
{
    /// <summary>
    /// 页面工厂的执行计划：把 <see cref="PageCtorShape"/> 的判定结果整理成工厂可直接消费的数据。
    /// <para>纯数据对象，不引用容器与 UI；实际实例化由 UI 侧的 <c>PageFactory</c> 完成。</para>
    /// </summary>
    public sealed class PageFactoryPlan
    {
        private readonly PageCtorShape _shape;

        private PageFactoryPlan(PageCtorShape shape) => _shape = shape;

        /// <summary>形状类别。</summary>
        public PageCtorShapeKind Kind => _shape.Kind;

        /// <summary>页面类型。</summary>
        public Type PageType => _shape.PageType;

        /// <summary>页面登记的 ViewModel 类型。</summary>
        public Type ViewModelType => _shape.ViewModelType;

        /// <summary>唯一 public 构造；无 public 构造时为 null。</summary>
        public ConstructorInfo? Constructor => _shape.Constructor;

        /// <summary>VM 参数在构造参数中的位置；无 VM 参数时为 -1。</summary>
        public int ViewModelParameterIndex => _shape.ViewModelParameterIndex;

        /// <summary>无法创建时的全部原因。</summary>
        public IReadOnlyList<string> Violations => _shape.Violations;

        /// <summary>是否为旧式无参构造页面。</summary>
        public bool IsLegacy => _shape.IsLegacy;

        /// <summary>是否为构造注入 ViewModel 的新式页面。</summary>
        public bool IsViewModelInjected => _shape.IsViewModelInjected;

        /// <summary>是否无法安全创建。</summary>
        public bool IsInvalid => _shape.IsInvalid;

        /// <summary>为页面与登记的 ViewModel 生成创建计划。</summary>
        public static PageFactoryPlan Create(Type pageType, Type viewModelType, Func<Type, bool> isService)
            => new(PageCtorShape.Resolve(pageType, viewModelType, isService));

        /// <summary>形状不可创建时显式失败，异常消息包含全部违规项。</summary>
        public void ThrowIfInvalid()
        {
            if (IsInvalid)
            {
                throw new InvalidOperationException(Describe());
            }
        }

        /// <summary>面向日志与异常的说明文本。</summary>
        public string Describe()
        {
            if (IsInvalid)
            {
                return $"页面类型 {PageType.Name} 的构造形状无效：{string.Join(" ", Violations)}";
            }

            return IsLegacy
                ? $"页面类型 {PageType.Name} 使用无参构造（legacy）。"
                : $"页面类型 {PageType.Name} 在参数 {ViewModelParameterIndex} 注入 {ViewModelType.Name}。";
        }
    }
}
