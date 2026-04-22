using System.Globalization;
using System.Windows.Controls;

namespace DataSimulator.App.Validation;

public sealed class DoubleRangeValidationRule : ValidationRule
{
    public double Minimum { get; set; } = double.MinValue;
    public double Maximum { get; set; } = double.MaxValue;

    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var text = value as string ?? string.Empty;
        var trimmed = text.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return new ValidationResult(false, $"Enter a value from {Minimum} to {Maximum}.");
        }

        var normalized = trimmed.Replace(',', '.');
        if (!double.TryParse(normalized, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
        {
            return new ValidationResult(false, "Enter a valid decimal number.");
        }

        if (parsed < Minimum || parsed > Maximum)
        {
            return new ValidationResult(false, $"Enter a value from {Minimum} to {Maximum}.");
        }

        return ValidationResult.ValidResult;
    }
}