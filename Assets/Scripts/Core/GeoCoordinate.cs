using System;

namespace GeoGame.Core
{
    [Serializable]
    public readonly struct GeoCoordinate : IEquatable<GeoCoordinate>
    {
        public readonly double Latitude;
        public readonly double Longitude;
        public readonly DateTime TimestampUtc;

        public GeoCoordinate(double latitude, double longitude, DateTime timestampUtc)
        {
            Latitude = Math.Clamp(latitude, -90.0, 90.0);
            Longitude = Math.Clamp(longitude, -180.0, 180.0);
            TimestampUtc = timestampUtc;
        }

        public GeoCoordinate(double latitude, double longitude)
            : this(latitude, longitude, DateTime.UtcNow)
        {
        }

        public bool Equals(GeoCoordinate other) =>
            Latitude.Equals(other.Latitude) &&
            Longitude.Equals(other.Longitude) &&
            TimestampUtc.Equals(other.TimestampUtc);

        public override bool Equals(object obj) =>
            obj is GeoCoordinate other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(Latitude, Longitude, TimestampUtc);

        public override string ToString() =>
            $"({Latitude:F6}, {Longitude:F6} @ {TimestampUtc:HH:mm:ss}Z)";
    }
}
