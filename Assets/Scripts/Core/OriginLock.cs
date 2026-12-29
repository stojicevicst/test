namespace GeoGame.Core
{
    /// <summary>
    /// Locks a local origin on the first accepted GPS sample and allows one
    /// later relock when a clearly better fix arrives after a weak start.
    /// </summary>
    public sealed class OriginLock
    {
        private readonly double _goodAccuracyMeters;
        private readonly double _clearImprovementMeters;

        public bool IsLocked { get; private set; }
        public GeoCoordinate Origin { get; private set; }
        public double AccuracyMeters { get; private set; } = 999.0;

        public OriginLock(double goodAccuracyMeters = 15.0, double clearImprovementMeters = 10.0)
        {
            _goodAccuracyMeters = goodAccuracyMeters;
            _clearImprovementMeters = clearImprovementMeters;
        }

        public bool TryUpdate(
            GeoCoordinate sample,
            double accuracyMeters,
            bool allowRelock,
            out bool relocked)
        {
            relocked = false;

            if (!IsLocked)
            {
                Origin = sample;
                AccuracyMeters = accuracyMeters;
                IsLocked = true;
                return true;
            }

            if (!allowRelock)
                return false;

            if (AccuracyMeters <= _goodAccuracyMeters)
                return false;

            double improvement = AccuracyMeters - accuracyMeters;
            if (improvement < _clearImprovementMeters)
                return false;

            Origin = sample;
            AccuracyMeters = accuracyMeters;
            relocked = true;
            return true;
        }
    }
}
