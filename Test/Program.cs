using System;

using Test.Testing;

namespace Test
{
    internal static class Program
    {
        /// <summary>
        /// 默认运行自动化用例；传入 manual 运行原有的 Win32 交互演示程序。
        /// </summary>
        private static int Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "manual", StringComparison.OrdinalIgnoreCase))
            {
                ManualDemo.Run();
                return 0;
            }

            var runner = new TestRunner();
            Suites.NotificationQueueTests.Register(runner);
            Suites.NotificationSilentTests.Register(runner);
            Suites.NoticeLayoutTests.Register(runner);
            Suites.NotificationGuardTests.Register(runner);
            Suites.PageIdentityTests.Register(runner);
            Suites.PageRegistrationGuardTests.Register(runner);
            Suites.AppSettingsSaveTests.Register(runner);
            Suites.LocalizationTests.Register(runner);
            Suites.NavigationContractTests.Register(runner);
            Suites.NavigationFactoryTests.Register(runner);
            Suites.ShellSourceGuardTests.Register(runner);
            return runner.Run(args);
        }
    }
}
