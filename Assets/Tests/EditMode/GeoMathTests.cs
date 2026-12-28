using System;
using GeoGame.Core;
using NUnit.Framework;

namespace GeoGame.Core.Tests
{
    public class GeoMathTests
    {
        [Test]
        public void HaversineDistance_SamePoint_IsZero()
        {
            var point = new GeoCoordinate(37.774929, -122.419416, DateTime.UtcNow);
            Assert.AreEqual(0.0, GeoMath.HaversineDistanceMeters(point, point), 0.001);
        }

        [Test]
        public void HaversineDistance_KnownSanFranciscoPoints_IsAboutOneHundredMeters()
        {
            var a = new GeoCoordinate(37.774929, -122.419416, DateTime.UtcNow);
            var b = new GeoCoordinate(37.775829, -122.419416, DateTime.UtcNow);
            double distance = GeoMath.HaversineDistanceMeters(a, b);
            Assert.AreEqual(100.1, distance, 2.0);
        }

        [Test]
        public void IsWithinRadius_UsesInclusiveThreshold()
        {
            var player = new GeoCoordinate(37.774929, -122.419416, DateTime.UtcNow);
            var spawn = new GeoCoordinate(37.774929, -122.419416, DateTime.UtcNow);
            Assert.IsTrue(GeoMath.IsWithinRadiusMeters(player, spawn, 30.0));
        }

        [Test]
        public void CalculateSpeed_ZeroOrNegativeDeltaTime_ReturnsZero()
        {
            var start = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
            var previous = new GeoCoordinate(37.7748, -122.4193, start);
            var sameTime = new GeoCoordinate(37.7749, -122.4194, start);
            var earlier = new GeoCoordinate(37.7749, -122.4194, start.AddSeconds(-2));

            Assert.AreEqual(0.0, GeoMath.CalculateSpeedMetersPerSecond(previous, sameTime));
            Assert.AreEqual(0.0, GeoMath.CalculateSpeedMetersPerSecond(previous, earlier));
        }

        [Test]
        public void OffsetMeters_OneHundredMetersNorth_IsAboutOneHundredMeters()
        {
            var origin = new GeoCoordinate(37.774929, -122.419416, DateTime.UtcNow);
            var north = GeoProjection.OffsetMeters(origin, 0.0, 100.0);
            Assert.AreEqual(100.0, GeoMath.HaversineDistanceMeters(origin, north), 2.0);
        }

        [Test]
        public void CalculateSpeed_OneHundredMetersInTenSeconds_IsTenMetersPerSecond()
        {
            var start = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
            var previous = new GeoCoordinate(37.774929, -122.419416, start);
            var current = new GeoCoordinate(37.775829, -122.419416, start.AddSeconds(10));
            Assert.AreEqual(10.0, GeoMath.CalculateSpeedMetersPerSecond(previous, current), 0.3);
        }
    }
}
