using System.Globalization;
using System.Windows.Controls;

namespace DataSimulator.App.Validation;

public sealed class IntegerRangeValidationRule : ValidationRule
{
    public int Minimum { get; set; } = int.MinValue;
    public int Maximum { get; set; } = int.MaxValue;

    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var text = value as string ?? string.Empty;
        var trimmed = text.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return new ValidationResult(false, $"Enter a value from {Minimum} to {Maximum}.");
        }

        if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return new ValidationResult(false, "Enter a whole number.");
        }

        if (parsed < Minimum || parsed > Maximum)
        {
            return new ValidationResult(false, $"Enter a value from {Minimum} to {Maximum}.");
        }

        return ValidationResult.ValidResult;
    }
}