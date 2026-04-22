using System.Globalization;
using System.Net;
using System.Windows.Controls;

namespace DataSimulator.App.Validation;

public sealed class MulticastIpValidationRule : ValidationRule
{
    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var text = value as string ?? string.Empty;
        if (!IPAddress.TryParse(text.Trim(), out var address))
        {
            return new ValidationResult(false, "Enter a valid multicast IP address.");
        }

        var bytes = address.GetAddressBytes();
        var isMulticast = bytes.Length == 4 && bytes[0] >= 224 && bytes[0] <= 239;
        return isMulticast
            ? ValidationResult.ValidResult
            : new ValidationResult(false, "Use a multicast IP in the 224.0.0.0 to 239.255.255.255 range.");
    }
}