using System.Globalization;
using System.Windows;
using System.Windows.Data;
using DataSimulator.Core.Models;

namespace DataSimulator.App.Converters;

public sealed class TransportVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not TransportType transportType || parameter is not string transportList)
        {
            return Visibility.Collapsed;
        }

        var allowedTransports = transportList
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => Enum.TryParse<TransportType>(name, out var parsed) ? parsed : (TransportType?)null)
            .OfType<TransportType>();

        return allowedTransports.Contains(transportType) ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}