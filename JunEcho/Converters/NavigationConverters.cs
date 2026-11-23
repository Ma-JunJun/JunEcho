using CommonModel.Entities.Navigation;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;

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
            if (value is not NavigationIcon icon)
            {
                throw new ArgumentException(
                    $"期望 NavigationIcon，实际为 {value?.GetType().Name ?? "null"}。",
                    nameof(value));
            }

            // 穷尽映射，不留兜底：新增 NavigationIcon 成员时这里会编译报错（CS8509 已提升为错误）。
            return icon switch
            {
                NavigationIcon.Message => Symbol.Message,
                NavigationIcon.Emoji => Symbol.Emoji,
                NavigationIcon.OpenFile => Symbol.OpenFile,
                NavigationIcon.Video => Symbol.Video,
                NavigationIcon.BrowsePhotos => Symbol.BrowsePhotos,
                NavigationIcon.Scan => Symbol.Scan,
                NavigationIcon.People => Symbol.People,
                NavigationIcon.Add => Symbol.Add,
            };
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
}