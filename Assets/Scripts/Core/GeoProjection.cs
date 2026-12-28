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
    }
}
