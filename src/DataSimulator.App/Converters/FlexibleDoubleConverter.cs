using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace DataSimulator.App.Converters;

public sealed class FlexibleDoubleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is double doubleValue
            ? doubleValue.ToString("0.##########", CultureInfo.InvariantCulture)
            : string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value as string ?? string.Empty;
        var trimmed = text.Trim();

        if (string.IsNullOrEmpty(trimmed) || trimmed is "-" or "+" || trimmed.EndsWith('.') || trimmed.EndsWith(','))
        {
            return Binding.DoNothing;
        }

        var normalized = trimmed.Replace(',', '.');
        if (double.TryParse(normalized, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsedInvariant))
        {
            return parsedInvariant;
        }

        if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowLeadingSign, culture, out var parsedCulture))
        {
            return parsedCulture;
        }

        return Binding.DoNothing;
    }
}