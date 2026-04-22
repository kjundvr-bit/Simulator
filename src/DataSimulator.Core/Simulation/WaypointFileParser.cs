using System.Globalization;
using DataSimulator.Core.Models;

namespace DataSimulator.Core.Simulation;

/// <summary>
/// Parses QGroundControl / Mission Planner waypoint files (QGC WPL 110 format).
/// Extracts NAV_WAYPOINT (command 16) entries as lat/lon positions.
/// </summary>
public static class WaypointFileParser
{
    private const int NavWaypointCommand = 16;

    public static List<WaypointPosition> Parse(string filePath)
    {
        var lines = File.ReadAllLines(filePath);
        if (lines.Length == 0)
            throw new InvalidOperationException("Waypoint file is empty.");

        // First line should be the header, e.g. "QGC WPL 110"
        if (!lines[0].StartsWith("QGC WPL", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Not a valid QGC waypoint file. Expected header 'QGC WPL <version>'.");

        var waypoints = new List<WaypointPosition>();

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrEmpty(line))
                continue;

            // Format: INDEX CURRENT FRAME COMMAND P1 P2 P3 P4 LAT LON ALT AUTOCONTINUE
            var fields = line.Split('\t');
            if (fields.Length < 12)
                continue;

            if (!int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var command))
                continue;

            if (command != NavWaypointCommand)
                continue;

            if (!double.TryParse(fields[8], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat))
                continue;

            if (!double.TryParse(fields[9], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
                continue;

            // Skip the home/launch position at index 0 with 0,0 coordinates
            if (lat == 0.0 && lon == 0.0)
                continue;

            waypoints.Add(new WaypointPosition(lat, lon));
        }

        if (waypoints.Count < 2)
            throw new InvalidOperationException($"Waypoint file must contain at least 2 NAV_WAYPOINT positions. Found {waypoints.Count}.");

        return waypoints;
    }
}
