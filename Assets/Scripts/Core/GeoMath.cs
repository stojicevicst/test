using System;

namespace GeoGame.Core
{
    public static class GeoMath
    {
        public const double EarthRadiusMeters = 6371000.0;
        private const double DegToRad = Math.PI / 180.0;

        public static double HaversineDistanceMeters(GeoCoordinate a, GeoCoordinate b)
        {
            double dLat = (b.Latitude - a.Latitude) * DegToRad;
            double dLon = (b.Longitude - a.Longitude) * DegToRad;

            double lat1 = a.Latitude * DegToRad;
            double lat2 = b.Latitude * DegToRad;

            double sinDLat = Math.Sin(dLat * 0.5);
            double sinDLon = Math.Sin(dLon * 0.5);

            double h = (sinDLat * sinDLat) +
                       (Math.Cos(lat1) * Math.Cos(lat2) * sinDLon * sinDLon);

            double c = 2.0 * Math.Atan2(Math.Sqrt(h), Math.Sqrt(1.0 - h));
            return EarthRadiusMeters * c;
        }

        public static bool IsWithinRadiusMeters(GeoCoordinate player, GeoCoordinate target, double radiusMeters)
        {
            return HaversineDistanceMeters(player, target) <= radiusMeters;
        }

        public static double CalculateSpeedMetersPerSecond(GeoCoordinate previous, GeoCoordinate current)
        {
            double timeSeconds = (current.TimestampUtc - previous.TimestampUtc).TotalSeconds;
            if (timeSeconds <= 0.0)
                return 0.0;

            double distanceMeters = HaversineDistanceMeters(previous, current);
            return distanceMeters / timeSeconds;
        }
    }
}
