using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CommonModel.Theming
{
    /// <summary>
    /// 主题 JSON 序列化（配置层与导入/导出共用）。
    /// 颜色统一为字符串，#AARRGGBB；枚举以字符串写出，便于人工编辑。
    /// </summary>
    public static class ThemeJson
    {
        public static JsonSerializerOptions Options { get; } = CreateOptions();

        private static JsonSerializerOptions CreateOptions()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNameCaseInsensitive = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }

        public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

        public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);

        /// <summary>规范化颜色字符串为 #AARRGGBB；无效输入返回原值。</summary>
        public static string NormalizeColor(string? hex)
            => ThemeColor.TryParse(hex, out var argb)
                ? ThemeColor.ToHex(argb)
                : (hex ?? string.Empty);

        /// <summary>把 0-1 的比例限制在合法范围。</summary>
        public static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);

        /// <summary>字重合法化（100-900）。</summary>
        public static int ClampWeight(int weight)
        {
            var clamped = Math.Clamp(weight, 100, 900);
            return (int)(Math.Round(clamped / 100d, MidpointRounding.AwayFromZero) * 100);
        }

        /// <summary>把字重整数格式化为 UI 显示文本。</summary>
        public static string WeightToText(int weight) => weight switch
        {
            100 => "Thin (100)",
            200 => "ExtraLight (200)",
            300 => "Light (300)",
            400 => "Normal (400)",
            500 => "Medium (500)",
            600 => "SemiBold (600)",
            700 => "Bold (700)",
            800 => "ExtraBold (800)",
            900 => "Black (900)",
            _ => weight.ToString(CultureInfo.InvariantCulture)
        };
    }
}
