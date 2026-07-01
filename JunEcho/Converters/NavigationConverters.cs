using CommonModel.Entities.Navigation;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;

using System;

namespace JunEcho.Converters
{
    /// <summary>
    /// Maps NavigationIcon enum to WinUI Symbol at the View boundary.
    /// Keeps UI types (Symbol) confined to the View/Converter layer.
    /// </summary>
    public class NavigationIconToSymbolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (value is NavigationIcon icon)
            {
                return icon switch
                {
                    NavigationIcon.Message      => Symbol.Message,
                    NavigationIcon.Emoji        => Symbol.Emoji,
                    NavigationIcon.OpenFile     => Symbol.OpenFile,
                    NavigationIcon.Video        => Symbol.Video,
                    NavigationIcon.BrowsePhotos => Symbol.BrowsePhotos,
                    NavigationIcon.Scan         => Symbol.Scan,
                    NavigationIcon.People       => Symbol.People,
                    _                            => Symbol.Add,
                };
            }
            return Symbol.Add;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
            => throw new NotImplementedException();
    }

    /// <summary>
    /// Converts bool to Visibility at the View boundary.
    /// </summary>
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
            => (value is true) ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, string language)
            => throw new NotImplementedException();
    }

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

