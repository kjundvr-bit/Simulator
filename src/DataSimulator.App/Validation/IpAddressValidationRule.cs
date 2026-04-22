using System.Globalization;
using System.Net;
using System.Windows.Controls;

namespace DataSimulator.App.Validation;

public sealed class IpAddressValidationRule : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var text = value as string ?? string.Empty;
        if (IPAddress.TryParse(text.Trim(), out _))
        {
            return ValidationResult.ValidResult;
        }

        return new ValidationResult(false, "Enter a valid IP address.");
    }
}