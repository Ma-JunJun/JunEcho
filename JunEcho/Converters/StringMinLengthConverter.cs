using Microsoft.UI.Xaml.Data;
using System;

namespace JunEcho.Converters
{
    /// <summary>字符串长度 < 6 时返回 false，禁止交互。</summary>
    public class StringMinLengthConverter : IValueConverter
    {
        public int MinLength { get; set; } = 6;

        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (value is string s && s.Length >= MinLength)
                return true;
            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }
}
