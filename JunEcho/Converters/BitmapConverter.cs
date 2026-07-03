using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JunEcho.Converters
{
    /// <summary>
    /// Converts a string image path to a BitmapImage with DecodePixelWidth set,
    /// so the decoder produces a small bitmap instead of loading full resolution.
    /// </summary>
    public class PathToBitmapImageConverter : IValueConverter
    {
        public int DecodePixelWidth { get; set; } = 64;
        public int DecodePixelHeight { get; set; } = 64;

        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (value is string path && !string.IsNullOrEmpty(path))
            {
                return new BitmapImage(new Uri(path))
                {
                    DecodePixelWidth = DecodePixelWidth,
                    DecodePixelHeight = DecodePixelHeight,
                    AutoPlay = false
                };
            }
            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
            => throw new NotImplementedException();
    }
}
