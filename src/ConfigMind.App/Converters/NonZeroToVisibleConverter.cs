using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ConfigMind.App.Converters;

/// <summary>Shows an element only when a count is above zero.</summary>
public sealed class NonZeroToVisibleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int count && count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
