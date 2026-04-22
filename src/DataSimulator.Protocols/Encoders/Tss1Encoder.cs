using System.Globalization;
using DataSimulator.Core.Models;

namespace DataSimulator.Protocols.Encoders;

public static class Tss1Encoder
{
    public static string Build(SimulatorState state, char status = 'F')
    {
        var aa = EncodeSwayAcceleration(state.SwayAccelMs2);
        var bbbb = EncodeHeaveAcceleration(state.HeaveAccelMs2);

        var (heaveSign, hhhh) = EncodeSignedCm(state.HeaveM * 100.0);
        var (rollSign, rrrr) = EncodeSignedHundredths(state.RollDeg * 100.0);
        var (pitchSign, pppp) = EncodeSignedHundredths(state.PitchDeg * 100.0);

        return string.Create(CultureInfo.InvariantCulture, $":{aa}{bbbb} {heaveSign}{hhhh}{status} {rollSign}{rrrr} {pitchSign}{pppp}\r\n");
    }

    private static string EncodeSwayAcceleration(double swayMs2)
    {
        var raw = (int)Math.Round(swayMs2 / 0.03835, MidpointRounding.AwayFromZero);
        raw = Math.Clamp(raw, 0, 0xFF);
        return raw.ToString("X2", CultureInfo.InvariantCulture);
    }

    private static string EncodeHeaveAcceleration(double heaveMs2)
    {
        var raw = (int)Math.Round(heaveMs2 / 0.000625, MidpointRounding.AwayFromZero);
        raw = Math.Clamp(raw, 0, 0xFFFF);
        return raw.ToString("X4", CultureInfo.InvariantCulture);
    }

    private static (char Sign, string Digits) EncodeSignedCm(double centimeters)
    {
        var sign = centimeters < 0 ? '-' : ' ';
        var magnitude = Math.Clamp((int)Math.Abs(Math.Round(centimeters, MidpointRounding.AwayFromZero)), 0, 9999);
        return (sign, magnitude.ToString("0000", CultureInfo.InvariantCulture));
    }

    private static (char Sign, string Digits) EncodeSignedHundredths(double hundredths)
    {
        var sign = hundredths < 0 ? '-' : ' ';
        var magnitude = Math.Clamp((int)Math.Abs(Math.Round(hundredths, MidpointRounding.AwayFromZero)), 0, 9999);
        return (sign, magnitude.ToString("0000", CultureInfo.InvariantCulture));
    }
}
