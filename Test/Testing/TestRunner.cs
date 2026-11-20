using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Test.Testing
{
    /// <summary>
    /// 零依赖的控制台测试台。用例按“分组 / 名称”注册，失败返回非 0 退出码，便于重复运行与 CI 接入。
    /// <para>用法：dotnet run --project Test [-- --list] [-- --filter 关键字]</para>
    /// </summary>
    public sealed class TestRunner
    {
        private readonly List<TestCase> _cases = new();
        private readonly List<PendingCase> _pending = new();
        private readonly List<string> _errors = new();

        /// <summary>注册一个用例。<paramref name="group"/> 用于分类，<paramref name="name"/> 需在组内唯一。</summary>
        public TestRunner Add(string group, string name, Action body)
        {
            if (_cases.Any(c => c.Group == group && c.Name == name))
                throw new InvalidOperationException($"重复注册用例：{group} / {name}");
            _cases.Add(new TestCase(group, name, body));
            return this;
        }

        /// <summary>登记一个暂不执行的用例（依赖尚未具备），只展示不计入失败。</summary>
        public TestRunner AddPending(string group, string name, string reason)
        {
            _pending.Add(new PendingCase(group, name, reason));
            return this;
        }

        /// <summary>执行并返回进程退出码：0 表示全部通过（或无事可做），1 表示有失败用例。</summary>
        public int Run(string[] args)
        {
            var listOnly = args.Any(a => a is "--list" or "-l");
            var filter = GetOption(args, "--filter", "-f");

            var selected = string.IsNullOrWhiteSpace(filter)
                ? _cases
                : _cases.Where(c => c.Group.Contains(filter, StringComparison.OrdinalIgnoreCase)
                                    || c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                        .ToList();
            var pending = string.IsNullOrWhiteSpace(filter)
                ? _pending
                : _pending.Where(c => c.Group.Contains(filter, StringComparison.OrdinalIgnoreCase)
                                      || c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                          .ToList();

            if (listOnly)
            {
                foreach (var c in selected)
                    Console.WriteLine($"{c.Group} :: {c.Name}");
                foreach (var c in pending)
                    Console.WriteLine($"{c.Group} :: {c.Name}  [PENDING] {c.Reason}");
                Console.WriteLine($"共 {selected.Count} 个用例，{pending.Count} 个待启用。");
                return 0;
            }

            if (selected.Count == 0 && pending.Count == 0)
            {
                Console.WriteLine("没有已注册的用例（或过滤条件未匹配）。使用 --list 查看全部用例。");
                return 0;
            }

            Console.WriteLine($"开始运行 {selected.Count} 个用例……");
            var failed = 0;
            var currentGroup = (string?)null;

            foreach (var c in selected)
            {
                if (currentGroup != c.Group)
                {
                    currentGroup = c.Group;
                    Console.WriteLine($"[{currentGroup}]");
                }

                var sw = Stopwatch.StartNew();
                try
                {
                    c.Body();
                    sw.Stop();
                    Console.WriteLine($"  PASS  {c.Name} ({sw.ElapsedMilliseconds} ms)");
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    failed++;
                    Console.WriteLine($"  FAIL  {c.Name}");
                    Console.WriteLine($"        {Describe(ex)}");
                }
            }

            Console.WriteLine();
            Console.WriteLine($"通过 {selected.Count - failed} / {selected.Count}，失败 {failed}。");
            if (pending.Count > 0)
            {
                Console.WriteLine($"待启用 {pending.Count} 个：");
                foreach (var p in pending)
                    Console.WriteLine($"  PENDING  {p.Group} :: {p.Name} —— {p.Reason}");
            }
            if (_errors.Count > 0)
            {
                Console.WriteLine("运行器错误：");
                foreach (var e in _errors)
                    Console.WriteLine($"  {e}");
            }

            return failed == 0 ? 0 : 1;
        }

        private static string Describe(Exception ex)
        {
            var text = $"{ex.GetType().Name}: {ex.Message}";
            return ex is AssertException ? text : $"{text}{Environment.NewLine}        {ex.StackTrace?.Replace(Environment.NewLine, Environment.NewLine + "        ")}";
        }

        private static string? GetOption(string[] args, params string[] names)
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (!names.Any(n => string.Equals(args[i], n, StringComparison.OrdinalIgnoreCase)))
                    continue;
                if (i + 1 < args.Length && !args[i + 1].StartsWith('-'))
                    return args[i + 1];
            }

            return null;
        }

        private sealed record TestCase(string Group, string Name, Action Body);

        private sealed record PendingCase(string Group, string Name, string Reason);
    }
}
