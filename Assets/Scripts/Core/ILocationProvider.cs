using System;

namespace GeoGame.Core
{
    public interface ILocationProvider
    {
        GeoCoordinate CurrentLocation { get; }
        bool IsReady { get; }
        event Action<GeoCoordinate> OnLocationUpdated;
    }
}
