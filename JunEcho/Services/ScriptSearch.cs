using JunEcho.Services.Impl;

using System;

namespace JunEcho.Services
{
    /// <summary>
    /// 话术检索的静态兜底入口。主路径应通过 DI 注入 <see cref="IScriptSearchService"/>；
    /// 只有在无法注入时（例如早期启动阶段）才使用这里。
    /// </summary>
    public static class ScriptSearch
    {
        private static readonly Lazy<IScriptSearchService> _default =
            new(() => new ScriptSearchService(new SqlClient.SqliteHelper()));

        private static IScriptSearchService? _current;

        [Obsolete("优先通过 DI 注入 IScriptSearchService；此静态入口仅作兜底。")]
        public static IScriptSearchService Current => _current ?? _default.Value;

        [Obsolete("优先通过 DI 注入 IScriptSearchService；此方法仅为极少数无法注入的场景保留。")]
        public static void Use(IScriptSearchService service)
        {
            _current = service ?? throw new ArgumentNullException(nameof(service));
        }
    }
}
