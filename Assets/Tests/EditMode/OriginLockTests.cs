using System;
using GeoGame.Core;
using NUnit.Framework;

namespace GeoGame.Core.Tests
{
    public class OriginLockTests
    {
        [Test]
        public void FirstSample_LocksOrigin()
        {
            var originLock = new OriginLock();
            var sample = new GeoCoordinate(44.787, 20.378, DateTime.UtcNow);

            Assert.IsTrue(originLock.TryUpdate(sample, 32.0, allowRelock: true, out bool relocked));
            Assert.IsFalse(relocked);
            Assert.IsTrue(originLock.IsLocked);
            Assert.AreEqual(32.0, originLock.AccuracyMeters);
        }

        [Test]
        public void WeakLock_RelocksWhenAccuracyClearlyImproves()
        {
            var originLock = new OriginLock(goodAccuracyMeters: 15.0, clearImprovementMeters: 10.0);
            var first = new GeoCoordinate(44.7870, 20.3780, DateTime.UtcNow);
            var better = new GeoCoordinate(44.7871, 20.3781, DateTime.UtcNow);

            originLock.TryUpdate(first, 34.0, allowRelock: true, out _);
            Assert.IsTrue(originLock.TryUpdate(better, 12.0, allowRelock: true, out bool relocked));
            Assert.IsTrue(relocked);
            Assert.AreEqual(better.Latitude, originLock.Origin.Latitude, 0.0000001);
            Assert.AreEqual(12.0, originLock.AccuracyMeters);
        }

        [Test]
        public void SmallImprovement_DoesNotRelock()
        {
            var originLock = new OriginLock(goodAccuracyMeters: 15.0, clearImprovementMeters: 10.0);
            var first = new GeoCoordinate(44.7870, 20.3780, DateTime.UtcNow);
            var next = new GeoCoordinate(44.7871, 20.3781, DateTime.UtcNow);

            originLock.TryUpdate(first, 34.0, allowRelock: true, out _);
            Assert.IsFalse(originLock.TryUpdate(next, 28.0, allowRelock: true, out bool relocked));
            Assert.IsFalse(relocked);
            Assert.AreEqual(first.Latitude, originLock.Origin.Latitude, 0.0000001);
        }

        [Test]
        public void GoodLock_DoesNotRelock()
        {
            var originLock = new OriginLock(goodAccuracyMeters: 15.0, clearImprovementMeters: 10.0);
            var first = new GeoCoordinate(44.7870, 20.3780, DateTime.UtcNow);
            var next = new GeoCoordinate(44.7871, 20.3781, DateTime.UtcNow);

            originLock.TryUpdate(first, 8.0, allowRelock: true, out _);
            Assert.IsFalse(originLock.TryUpdate(next, 4.0, allowRelock: true, out _));
            Assert.AreEqual(8.0, originLock.AccuracyMeters);
        }

        [Test]
        public void RelockDisabled_KeepsWeakOrigin()
        {
            var originLock = new OriginLock();
            var first = new GeoCoordinate(44.7870, 20.3780, DateTime.UtcNow);
            var better = new GeoCoordinate(44.7871, 20.3781, DateTime.UtcNow);

            originLock.TryUpdate(first, 34.0, allowRelock: true, out _);
            Assert.IsFalse(originLock.TryUpdate(better, 10.0, allowRelock: false, out bool relocked));
            Assert.IsFalse(relocked);
            Assert.AreEqual(first.Latitude, originLock.Origin.Latitude, 0.0000001);
        }
    }
}
