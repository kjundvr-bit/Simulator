using System.Globalization;
using System.Text;
using DataSimulator.Core.Models;

namespace DataSimulator.Protocols.Encoders;

public static class NmeaEncoder
{
    public static string BuildZda(DateTime utcTime)
    {
        var payload = string.Join(",",
            "GPZDA",
            utcTime.ToString("HHmmss.00", CultureInfo.InvariantCulture),
            utcTime.ToString("dd", CultureInfo.InvariantCulture),
            utcTime.ToString("MM", CultureInfo.InvariantCulture),
            utcTime.ToString("yyyy", CultureInfo.InvariantCulture),
            "00",
            "00");

        return WrapWithChecksum(payload);
    }

    public static string BuildGga(SimulatorState state)
    {
        var utc = state.UtcTime.ToString("HHmmss.fff", CultureInfo.InvariantCulture);
        var (latValue, latHem) = FormatLatitude(state.LatitudeDeg);
        var (lonValue, lonHem) = FormatLongitude(state.LongitudeDeg);
        var ellipsoidHeight = state.EllipsoidHeightM.ToString("0.0", CultureInfo.InvariantCulture);

        // GGA fixed fields per current requirement: quality=4, sats=05, hdop=3.
        // Ellipsoid height calculation: field 9 + field 11 = user-entered ellipsoid height.
        // So field 9 = ellipsoidHeight + 1, field 11 = -1.
        var field9 = (state.EllipsoidHeightM + 1).ToString("0.0", CultureInfo.InvariantCulture);
        var field11 = "-1";
        var payload = string.Join(",",
            "GPGGA",
            utc,
            latValue,
            latHem,
            lonValue,
            lonHem,
            "4",
            "05",
            "3",
            field9,
            "M",
            field11,
            "M",
            string.Empty,
            string.Empty);

        return WrapWithChecksum(payload);
    }

    public static string BuildHdt(SimulatorState state)
    {
        var heading = NormalizeHeading(state.HeadingDegTrue).ToString("0.0", CultureInfo.InvariantCulture);
        var payload = $"GPHDT,{heading},T";
        return WrapWithChecksum(payload);
    }

    private static (string Value, string Hemisphere) FormatLatitude(double latitude)
    {
        var hemi = latitude >= 0 ? "N" : "S";
        var abs = Math.Abs(latitude);
        var degrees = (int)Math.Floor(abs);
        var minutes = (abs - degrees) * 60.0;
        return ($"{degrees:00}{minutes:00.0000}", hemi);
    }

    private static (string Value, string Hemisphere) FormatLongitude(double longitude)
    {
        var hemi = longitude >= 0 ? "E" : "W";
        var abs = Math.Abs(longitude);
        var degrees = (int)Math.Floor(abs);
        var minutes = (abs - degrees) * 60.0;
        return ($"{degrees:000}{minutes:00.0000}", hemi);
    }

    private static double NormalizeHeading(double heading)
    {
        var normalized = heading % 360.0;
        return normalized < 0 ? normalized + 360.0 : normalized;
    }

    private static string WrapWithChecksum(string payload)
    {
        var checksum = 0;
        foreach (var ch in payload)
        {
            checksum ^= ch;
        }

        return $"${payload}*{checksum:X2}";
    }
}
