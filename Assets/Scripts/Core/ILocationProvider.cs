using System;

namespace GeoGame.Core
{
    public interface ILocationProvider
    {
        GeoCoordinate CurrentLocation { get; }
        bool IsReady { get; }
        string StatusMessage { get; }
        double HorizontalAccuracyMeters { get; }
        event Action<GeoCoordinate> OnLocationUpdated;
    }
}
