using CommonModel.Entities;

using Microsoft.UI.Xaml.Data;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JunEcho.Converters
{
    public class ObjectToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
            => value != null;

        public object ConvertBack(object value, Type targetType, object parameter, string language)
            =>  new EmojiItem();
    }
}
