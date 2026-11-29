using System;

namespace CommonModel.Common
{
    /// <summary>
    /// 给服务层异常附加资源 key，UI 层按当前语言翻译；不改变异常类型与原有消息。
    /// </summary>
    public static class LocalizableError
    {
        /// <summary>异常 Data 中存放本地化载荷的键。</summary>
        public const string DataKey = "JunEcho.LocalizableError";

        /// <summary>附加资源 key 与格式化参数，返回原异常以便直接 throw。</summary>
        public static T WithLocalization<T>(this T exception, string key, params object[] arguments)
            where T : Exception
        {
            ArgumentNullException.ThrowIfNull(exception);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            exception.Data[DataKey] = new LocalizableErrorPayload(key, arguments ?? []);
            return exception;
        }

        /// <summary>尝试读取异常上的本地化载荷。</summary>
        public static bool TryGet(Exception? exception, out string key, out object[] arguments)
        {
            if (exception?.Data[DataKey] is LocalizableErrorPayload payload)
            {
                key = payload.Key;
                arguments = payload.Arguments;
                return true;
            }

            key = string.Empty;
            arguments = [];
            return false;
        }

        private sealed record LocalizableErrorPayload(string Key, object[] Arguments);
    }
}
