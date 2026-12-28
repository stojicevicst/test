using System;
using GeoGame.Core;
using NUnit.Framework;

namespace GeoGame.Core.Tests
{
    public class GpsJitterFilterTests
    {
        [Test]
        public void RejectsSampleWhenAccuracyIsWorseThanLimit()
        {
            var filter = new GpsJitterFilter(maxAccuracyMeters: 25.0, maxSpeedMps: 20.0);
            var sample = new GeoCoordinate(45.0, 16.0, DateTime.UtcNow);

            Assert.IsFalse(filter.TryAccept(sample, 40.0, out string reason));
            Assert.IsFalse(filter.HasAccepted);
            StringAssert.Contains("Accuracy", reason);
        }

        [Test]
        public void RejectsTeleportJump()
        {
            var start = new DateTime(2026, 12, 28, 14, 0, 0, DateTimeKind.Utc);
            var filter = new GpsJitterFilter(maxAccuracyMeters: 40.0, maxSpeedMps: 20.0);
            var first = new GeoCoordinate(45.0000, 16.0000, start);
            var jump = new GeoCoordinate(45.0100, 16.0000, start.AddSeconds(1));

            Assert.IsTrue(filter.TryAccept(first, 8.0, out _));
            Assert.IsFalse(filter.TryAccept(jump, 8.0, out string reason));
            StringAssert.Contains("jump", reason);
        }

        [Test]
        public void AcceptsWalkingSpeed()
        {
            var start = new DateTime(2026, 12, 28, 14, 0, 0, DateTimeKind.Utc);
            var filter = new GpsJitterFilter();
            var first = new GeoCoordinate(37.774929, -122.419416, start);
            var next = GeoProjection.OffsetMeters(first, 0.0, 8.0);
            next = new GeoCoordinate(next.Latitude, next.Longitude, start.AddSeconds(5));

            Assert.IsTrue(filter.TryAccept(first, 6.0, out _));
            Assert.IsTrue(filter.TryAccept(next, 6.0, out _));
            Assert.AreEqual(next.Latitude, filter.LastAccepted.Latitude, 0.000001);
        }
    }
}
