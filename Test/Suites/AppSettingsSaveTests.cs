using System;
using System.IO;

using CommonModel.Settings;

using Test.Testing;

namespace Test.Suites
{
    /// <summary>
    /// 应用设置落盘契约（CommonModel，纯文件逻辑，不依赖 WinUI）。
    /// <para>
    /// 数值/列表类变更走 400ms 延迟合并，<c>Save()</c> 必须立即冲刷——外壳退出路径
    /// 依赖的正是这一点，否则未到期的变更会随进程结束丢失。
    /// </para>
    /// </summary>
    internal static class AppSettingsSaveTests
    {
        internal static void Register(TestRunner runner)
        {
            runner.Add(
                "settings.save",
                "Save() 立即冲刷延迟合并的数值变更（退出落盘依赖）",
                SaveFlushesPendingDebouncedChange);
        }

        private static void SaveFlushesPendingDebouncedChange()
        {
            var directory = Path.Combine(Path.GetTempPath(), $"junecho-settings-{Guid.NewGuid():N}");
            var path = Path.Combine(directory, "app-settings.json");

            try
            {
                // 传 10 秒长延迟而不是生产默认的 400ms：只为消除“两次调用间机器停顿超过 400ms、
                // 计时器抢先落盘”的真实时钟竞态；下面仍要求 SetSuperInput 后文件不存在，
                // 断言的是“延迟队列未落盘”，不是放宽测试。
                using var service = new JsonAppSettingsService(path, TimeSpan.FromSeconds(10));

                // 只改数值：按契约走延迟合并，不应立即写盘。
                service.SetSuperInput(bottomOffset: 120);
                Assert.Equal(120, service.SuperInputBottomOffset, "数值变更应已进入内存文档。");
                Assert.False(
                    File.Exists(path),
                    "数值类变更出现了立即写盘；该用例将无法区分延迟队列与 Save() 的冲刷行为。");

                service.Save();

                // 必须在 Dispose 之前重新加载：Dispose 自身也会落盘，先 Dispose 会让用例失去区分力。
                using var reloaded = new JsonAppSettingsService(path);
                Assert.Equal(120, reloaded.SuperInputBottomOffset, "Save() 之后重新加载应看到延迟队列中的变更。");
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
        }
    }
}
