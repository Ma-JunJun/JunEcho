using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Test.Testing
{
    /// <summary>
    /// 仓库布局的唯一读取入口。路径本身只在 Test.csproj 定义一次（MSBuild 属性 +
    /// AssemblyMetadata），测试代码不得再写死项目目录名或解决方案文件名。
    /// </summary>
    internal static class RepoLayout
    {
        private const string RootKey = "RepositoryRoot";
        private const string JunEchoKey = "JunEchoProjectDirectory";
        private const string CommonModelKey = "CommonModelProjectDirectory";

        internal static string RepositoryRoot { get; } = Normalize(RootKey);

        internal static string JunEchoDirectory { get; } = Normalize(JunEchoKey);

        internal static string CommonModelDirectory { get; } = Normalize(CommonModelKey);

        internal static string PageXamlDirectory => Path.Combine(JunEchoDirectory, "Views");

        internal static string ViewModelDirectory => Path.Combine(JunEchoDirectory, "ViewModel");

        private static string Normalize(string key)
        {
            var metadata = typeof(RepoLayout).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(item => item.Key == key);

            if (metadata is null || string.IsNullOrWhiteSpace(metadata.Value))
            {
                throw new InvalidOperationException(
                    $"缺少 AssemblyMetadata「{key}」，请检查 Test.csproj 的 RepoRoot/JunEchoDir 定义。");
            }

            return Path.GetFullPath(metadata.Value);
        }
    }
}
