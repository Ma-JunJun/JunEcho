using System.Globalization;

namespace CommonModel.Theming
{
    /// <summary>
    /// 颜色序列化工具。全仓库统一使用 #AARRGGBB 字符串；
    /// 解析时兼容 #RGB / #ARGB / #RRGGBB / 不带 # 前缀的写法，缺省 Alpha 视为 FF。
    /// </summary>
    public static class ThemeColor
    {
        /// <summary>把颜色字符串解析为 ARGB 整数。</summary>
        public static bool TryParse(string? hex, out uint argb)
        {
            argb = 0xFF000000;
            if (string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            var text = hex.Trim();
            if (text.StartsWith('#'))
            {
                text = text[1..];
            }

            foreach (var c in text)
            {
                if (!Uri.IsHexDigit(c))
                {
                    return false;
                }
            }

            switch (text.Length)
            {
                case 3: // RGB → RRGGBB，Alpha 补 FF
                    text = "FF" + ExpandShortHex(text);
                    break;
                case 4: // ARGB → AARRGGBB
                    text = ExpandShortHex(text);
                    break;
                case 6: // RRGGBB
                    text = "FF" + text;
                    break;
                case 8: // AARRGGBB
                    break;
                default:
                    return false;
            }

            argb = uint.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return true;
        }

        /// <summary>把 3/4 位缩写逐位展开（f → ff），得到 6/8 位。</summary>
        private static string ExpandShortHex(string text)
        {
            var builder = new System.Text.StringBuilder(text.Length * 2);
            foreach (var c in text)
            {
                builder.Append(c).Append(c);
            }
            return builder.ToString();
        }

        /// <summary>解析颜色字符串，失败时返回 fallback。</summary>
        public static uint Parse(string? hex, uint fallback = 0xFF000000)
            => TryParse(hex, out var argb) ? argb : fallback;

        /// <summary>把 ARGB 整数格式化为 #AARRGGBB。</summary>
        public static string ToHex(uint argb) => $"#{argb:X8}";

        /// <summary>按比例调整 Alpha（0-1），用于生成悬停/按下等派生色。</summary>
        public static string ApplyOpacity(string? hex, double opacity)
        {
            var argb = Parse(hex);
            var a = (uint)Math.Clamp(Math.Round(((argb >> 24) & 0xFF) * opacity), 0, 255);
            return ToHex((argb & 0x00FFFFFF) | (a << 24));
        }

        public static byte GetA(uint argb) => (byte)((argb >> 24) & 0xFF);

        public static byte GetR(uint argb) => (byte)((argb >> 16) & 0xFF);

        public static byte GetG(uint argb) => (byte)((argb >> 8) & 0xFF);

        public static byte GetB(uint argb) => (byte)(argb & 0xFF);
    }
}
