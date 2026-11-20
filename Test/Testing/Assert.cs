using System;
using System.Collections.Generic;
using System.Linq;

namespace Test.Testing
{
    /// <summary>
    /// 轻量断言集合。失败时抛出 <see cref="AssertException"/>，由 <see cref="TestRunner"/> 捕获并计为失败用例。
    /// </summary>
    public static class Assert
    {
        public static void True(bool condition, string? message = null)
        {
            if (!condition)
                throw new AssertException(message ?? "期望为 true，实际为 false。");
        }

        public static void False(bool condition, string? message = null)
        {
            if (condition)
                throw new AssertException(message ?? "期望为 false，实际为 true。");
        }

        public static void Null(object? value, string? message = null)
        {
            if (value is not null)
                throw new AssertException(message ?? $"期望为 null，实际为 {value}。");
        }

        public static void NotNull(object? value, string? message = null)
        {
            if (value is null)
                throw new AssertException(message ?? "期望非 null，实际为 null。");
        }

        public static void Equal<T>(T expected, T actual, string? message = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new AssertException(message ?? $"期望 {Format(expected)}，实际 {Format(actual)}。");
        }

        public static void NotEqual<T>(T notExpected, T actual, string? message = null)
        {
            if (EqualityComparer<T>.Default.Equals(notExpected, actual))
                throw new AssertException(message ?? $"期望不等于 {Format(notExpected)}，实际相同。");
        }

        public static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string? message = null)
        {
            var e = expected as IReadOnlyList<T> ?? expected.ToList();
            var a = actual as IReadOnlyList<T> ?? actual.ToList();
            if (e.Count != a.Count || !e.SequenceEqual(a))
                throw new AssertException(
                    message ?? $"序列不一致。期望 [{string.Join(", ", e.Select(x => Format(x)))}]，实际 [{string.Join(", ", a.Select(x => Format(x)))}]。");
        }

        /// <summary>断言委托抛出 <typeparamref name="TException"/>，并返回该异常实例。</summary>
        public static TException Throws<TException>(Action action, string? message = null)
            where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException ex)
            {
                return ex;
            }
            catch (Exception ex)
            {
                throw new AssertException(
                    message ?? $"期望抛出 {typeof(TException).Name}，实际抛出 {ex.GetType().Name}：{ex.Message}");
            }

            throw new AssertException(message ?? $"期望抛出 {typeof(TException).Name}，实际未抛出异常。");
        }

        private static string Format(object? value) => value switch
        {
            null => "null",
            string s => $"\"{s}\"",
            _ => value.ToString() ?? "null",
        };
    }

    public sealed class AssertException : Exception
    {
        public AssertException(string message) : base(message)
        {
        }
    }
}
