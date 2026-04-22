using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using DataSimulator.Core.Models;

namespace DataSimulator.App.Converters;

public sealed class Tss1StreamVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ObservableCollection<StreamSettings> streams)
        {
            return Visibility.Collapsed;
        }

        return streams.Any(s => s.MessageType == MessageType.Tss1 && s.Enabled)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
