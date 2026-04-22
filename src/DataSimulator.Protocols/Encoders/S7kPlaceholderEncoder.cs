using DataSimulator.Core.Models;
using System.Globalization;
using System.Text;

namespace DataSimulator.Protocols.Encoders;

public static class S7kPlaceholderEncoder
{
    public static byte[] Build(SimulatorState state, DateTime lastZdaUtc, int soundings, double swathAngleDeg, double nadirDepthM)
    {
        var validSoundings = soundings is 256 or 512 or 1024 ? soundings : 512;
        var safeSwath = Math.Clamp(swathAngleDeg, 1, 170);
        var safeDepth = Math.Max(0.1, nadirDepthM);
        var interpolatedOffsetMs = Math.Max(0, (state.UtcTime - lastZdaUtc).TotalMilliseconds);

        var sb = new StringBuilder(4096);
        sb.Append("S7K_PLACEHOLDER;");
        sb.Append("UTC=").Append(state.UtcTime.ToString("O", CultureInfo.InvariantCulture)).Append(';');
        sb.Append("ZDA_SYNC=").Append(lastZdaUtc.ToString("O", CultureInfo.InvariantCulture)).Append(';');
        sb.Append("INTERP_MS=").Append(interpolatedOffsetMs.ToString("0.###", CultureInfo.InvariantCulture)).Append(';');
        sb.Append("SND=").Append(validSoundings).Append(';');
        sb.Append("SWATH=").Append(safeSwath.ToString("0.##", CultureInfo.InvariantCulture)).Append(';');
        sb.Append("NADIR=").Append(safeDepth.ToString("0.##", CultureInfo.InvariantCulture)).Append(';');
        sb.Append("BEAMS=");

        var halfSwath = safeSwath / 2.0;
        var step = validSoundings > 1 ? safeSwath / (validSoundings - 1) : 0;

        for (var i = 0; i < validSoundings; i++)
        {
            var angleDeg = -halfSwath + (i * step);
            var angleRad = angleDeg * Math.PI / 180.0;
            var cos = Math.Cos(angleRad);
            var slantRange = safeDepth / Math.Max(0.05, cos);

            if (i > 0)
            {
                sb.Append('|');
            }

            sb.Append(i)
              .Append(':')
              .Append(angleDeg.ToString("0.###", CultureInfo.InvariantCulture))
              .Append(':')
              .Append(slantRange.ToString("0.###", CultureInfo.InvariantCulture));
        }

        return Encoding.ASCII.GetBytes(sb.ToString());
    }
}
