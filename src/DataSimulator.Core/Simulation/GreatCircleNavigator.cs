namespace DataSimulator.Core.Simulation;

public static class GreatCircleNavigator
{
    private const double EarthRadiusMeters = 6371008.8;

    public static (double LatitudeDeg, double LongitudeDeg) Step(
        double latitudeDeg,
        double longitudeDeg,
        double headingDeg,
        double distanceMeters)
    {
        var lat1 = DegreesToRadians(latitudeDeg);
        var lon1 = DegreesToRadians(longitudeDeg);
        var bearing = DegreesToRadians(headingDeg);
        var angularDistance = distanceMeters / EarthRadiusMeters;

        var sinLat1 = Math.Sin(lat1);
        var cosLat1 = Math.Cos(lat1);
        var sinAd = Math.Sin(angularDistance);
        var cosAd = Math.Cos(angularDistance);

        var lat2 = Math.Asin((sinLat1 * cosAd) + (cosLat1 * sinAd * Math.Cos(bearing)));

        var lon2 = lon1 + Math.Atan2(
            Math.Sin(bearing) * sinAd * cosLat1,
            cosAd - (sinLat1 * Math.Sin(lat2)));

        return (RadiansToDegrees(lat2), NormalizeLongitude(RadiansToDegrees(lon2)));
    }

    private static double NormalizeLongitude(double lonDeg)
    {
        var normalized = ((lonDeg + 540) % 360) - 180;
        return normalized;
    }

    private static double DegreesToRadians(double value) => value * Math.PI / 180.0;

    private static double RadiansToDegrees(double value) => value * 180.0 / Math.PI;
}
