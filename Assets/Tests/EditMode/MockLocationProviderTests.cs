using System;
using GeoGame.Core;
using NUnit.Framework;

namespace GeoGame.Core.Tests
{
    public class MockLocationProviderTests
    {
        [Test]
        public void Tick_MovesTowardWaypoint()
        {
            var start = new GeoCoordinate(37.774800, -122.419300, DateTime.UtcNow);
            var target = new GeoCoordinate(37.774929, -122.419416, DateTime.UtcNow);
            var provider = new MockLocationProvider(start);
            provider.SetSpeed(8.0);
            provider.SetWaypoints(new[] { target });

            double before = GeoMath.HaversineDistanceMeters(provider.CurrentLocation, target);
            provider.Tick(1.0);
            double after = GeoMath.HaversineDistanceMeters(provider.CurrentLocation, target);

            Assert.Less(after, before);
        }
    }
}
