using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace DataSimulator.App.Validation;

public sealed class SerialPortValidationRule : ValidationRule
{
    private static readonly Regex ComPortPattern = new("^COM[1-9][0-9]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var text = value as string ?? string.Empty;
        return ComPortPattern.IsMatch(text.Trim())
            ? ValidationResult.ValidResult
            : new ValidationResult(false, "Use a COM port name like COM5.");
    }
}