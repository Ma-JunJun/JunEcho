using CommonModel.Common.Navigation;

using Microsoft.Extensions.DependencyInjection;

using System;

namespace JunEcho.Navigation
{
    /// <summary>
    /// 按 <see cref="PageFactoryPlan"/> 创建页面。
    /// <para>legacy 页面（唯一 public 无参构造）只走 <see cref="Activator.CreateInstance(Type)"/>，
    /// 完全不解析 ViewModel；新式页面先解析登记 ViewModel，再用
    /// <see cref="ActivatorUtilities"/> 把同一实例注入页面构造。</para>
    /// <para>新式建页失败时，对已经解析出来的同一个 ViewModel 调用 <see cref="IDetachable.Detach"/>
    /// 后原样重抛；退订异常不得覆盖原始建页异常。</para>
    /// </summary>
    public sealed class PageFactory
    {
        private readonly IServiceProvider _services;
        private readonly IServiceProviderIsService? _serviceProbe;

        public PageFactory(IServiceProvider services)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _serviceProbe = services.GetService<IServiceProviderIsService>();
        }

        /// <summary>创建一次页面实例；失败直接抛，由导航编排层统一归类。</summary>
        /// <param name="pageType">目标页面类型。</param>
        /// <param name="viewModelType">页面登记的 ViewModel 类型。</param>
        public object Create(Type pageType, Type viewModelType)
        {
            ArgumentNullException.ThrowIfNull(pageType);
            ArgumentNullException.ThrowIfNull(viewModelType);

            var plan = PageFactoryPlan.Create(pageType, viewModelType, IsService);
            plan.ThrowIfInvalid();

            // TODO(b2): legacy 分支仅服务尚未迁移的表情/设置页；两页迁完并删除 Legacy 形状后一并移除。
            if (plan.IsLegacy)
            {
                return Activator.CreateInstance(plan.PageType)
                    ?? throw new InvalidOperationException($"页面工厂为 {plan.PageType.Name} 返回了 null。");
            }

            object? viewModel = null;
            try
            {
                viewModel = _services.GetRequiredService(plan.ViewModelType);
                return ActivatorUtilities.CreateInstance(_services, plan.PageType, viewModel);
            }
            catch
            {
                DetachQuietly(viewModel);
                throw;
            }
        }

        /// <summary>先探测注册关系，避免为了判定形状提前构造瞬时服务。</summary>
        private bool IsService(Type type)
            => _serviceProbe is not null
                ? _serviceProbe.IsService(type)
                : _services.GetService(type) is not null;

        private static void DetachQuietly(object? viewModel)
        {
            if (viewModel is not IDetachable detachable)
            {
                return;
            }

            try
            {
                detachable.Detach();
            }
            catch
            {
                // 原始建页异常是唯一需要抛出的失败；退订失败不能覆盖它。
            }
        }
    }
}
