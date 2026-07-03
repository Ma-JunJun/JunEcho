using Microsoft.UI.Xaml.Data;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JunEcho.Converters
{
    public class StringToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language) =>  value?.ToString()?.Trim() != string.Empty;

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            return new();
        }
    }
}
