using System;

namespace GeoGame.Core
{
    public static class GeoProjection
    {
        private const double DegToRad = Math.PI / 180.0;

        public static void ToLocalMeters(
            GeoCoordinate origin,
            GeoCoordinate point,
            out double eastMeters,
            out double northMeters)
        {
            double latRad = origin.Latitude * DegToRad;
            northMeters = (point.Latitude - origin.Latitude) * DegToRad * GeoMath.EarthRadiusMeters;
            eastMeters = (point.Longitude - origin.Longitude) * DegToRad * GeoMath.EarthRadiusMeters * Math.Cos(latRad);
        }

        public static GeoCoordinate OffsetMeters(GeoCoordinate origin, double eastMeters, double northMeters)
        {
            double latRad = origin.Latitude * DegToRad;
            double dLat = northMeters / (GeoMath.EarthRadiusMeters * DegToRad);
            double cosLat = Math.Cos(latRad);
            double dLon = Math.Abs(cosLat) < 1e-12
                ? 0.0
                : eastMeters / (GeoMath.EarthRadiusMeters * DegToRad * cosLat);

            return new GeoCoordinate(origin.Latitude + dLat, origin.Longitude + dLon, origin.TimestampUtc);
        }
    }
}
