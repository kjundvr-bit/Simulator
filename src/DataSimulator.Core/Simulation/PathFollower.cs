using DataSimulator.Core.Models;

namespace DataSimulator.Core.Simulation;

/// <summary>
/// Follows a polyline path defined by waypoints at a user-specified speed.
/// Interpolates positions between waypoints and computes heading from course over ground.
/// </summary>
public sealed class PathFollower
{
    private readonly List<WaypointPosition> _waypoints;
    private readonly double[] _cumulativeDistances;
    private readonly double _totalPathLength;
    private readonly PathEndBehavior _endBehavior;

    private double _distanceTraveled;
    private bool _pathComplete;

    public bool PathComplete => _pathComplete;

    public PathFollower(IReadOnlyList<WaypointPosition> waypoints, PathEndBehavior endBehavior)
    {
        if (waypoints.Count < 2)
            throw new ArgumentException("At least 2 waypoints are required.", nameof(waypoints));

        _waypoints = [.. waypoints];
        _endBehavior = endBehavior;

        // Pre-compute cumulative distances along the path.
        _cumulativeDistances = new double[_waypoints.Count];
        _cumulativeDistances[0] = 0;

        for (var i = 1; i < _waypoints.Count; i++)
        {
            var segmentDistance = HaversineDistance(
                _waypoints[i - 1].LatitudeDeg, _waypoints[i - 1].LongitudeDeg,
                _waypoints[i].LatitudeDeg, _waypoints[i].LongitudeDeg);
            _cumulativeDistances[i] = _cumulativeDistances[i - 1] + segmentDistance;
        }

        _totalPathLength = _cumulativeDistances[^1];
    }

    /// <summary>
    /// Advances along the path by the given distance and returns the interpolated position and heading.
    /// Returns null if the path is complete (Stop mode only).
    /// </summary>
    public (double LatitudeDeg, double LongitudeDeg, double HeadingDeg)? Advance(double distanceMeters)
    {
        if (_pathComplete)
            return null;

        _distanceTraveled += distanceMeters;

        if (_distanceTraveled >= _totalPathLength)
        {
            if (_endBehavior == PathEndBehavior.Stop)
            {
                _pathComplete = true;
                // Return the last waypoint with heading from the final segment.
                var last = _waypoints[^1];
                var prev = _waypoints[^2];
                var finalHeading = Bearing(prev.LatitudeDeg, prev.LongitudeDeg, last.LatitudeDeg, last.LongitudeDeg);
                return (last.LatitudeDeg, last.LongitudeDeg, finalHeading);
            }

            // Loop: wrap around.
            _distanceTraveled %= _totalPathLength;
        }

        // Find which segment we're on via binary search.
        var segmentIndex = FindSegmentIndex(_distanceTraveled);
        var segmentStart = _cumulativeDistances[segmentIndex];
        var segmentEnd = _cumulativeDistances[segmentIndex + 1];
        var segmentLength = segmentEnd - segmentStart;

        var fraction = segmentLength > 0 ? (_distanceTraveled - segmentStart) / segmentLength : 0;

        var from = _waypoints[segmentIndex];
        var to = _waypoints[segmentIndex + 1];

        var lat = from.LatitudeDeg + (fraction * (to.LatitudeDeg - from.LatitudeDeg));
        var lon = from.LongitudeDeg + (fraction * (to.LongitudeDeg - from.LongitudeDeg));
        var heading = Bearing(from.LatitudeDeg, from.LongitudeDeg, to.LatitudeDeg, to.LongitudeDeg);

        return (lat, lon, heading);
    }

    private int FindSegmentIndex(double distance)
    {
        var lo = 0;
        var hi = _cumulativeDistances.Length - 2;

        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (_cumulativeDistances[mid] <= distance)
                lo = mid;
            else
                hi = mid - 1;
        }

        return lo;
    }

    private static double Bearing(double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg)
    {
        var lat1 = DegreesToRadians(lat1Deg);
        var lat2 = DegreesToRadians(lat2Deg);
        var dLon = DegreesToRadians(lon2Deg - lon1Deg);

        var y = Math.Sin(dLon) * Math.Cos(lat2);
        var x = (Math.Cos(lat1) * Math.Sin(lat2)) - (Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(dLon));

        var bearing = Math.Atan2(y, x);
        return (RadiansToDegrees(bearing) + 360) % 360;
    }

    private static double HaversineDistance(double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg)
    {
        const double R = 6371008.8;

        var dLat = DegreesToRadians(lat2Deg - lat1Deg);
        var dLon = DegreesToRadians(lon2Deg - lon1Deg);
        var lat1 = DegreesToRadians(lat1Deg);
        var lat2 = DegreesToRadians(lat2Deg);

        var a = (Math.Sin(dLat / 2) * Math.Sin(dLat / 2)) +
                (Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2));
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

        return R * c;
    }

    private static double DegreesToRadians(double value) => value * Math.PI / 180.0;
    private static double RadiansToDegrees(double value) => value * 180.0 / Math.PI;
}
