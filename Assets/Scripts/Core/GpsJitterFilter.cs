namespace GeoGame.Core
{
    public sealed class GpsJitterFilter
    {
        private readonly double _maxAccuracyMeters;
        private readonly double _maxSpeedMps;
        private bool _hasAccepted;
        private GeoCoordinate _lastAccepted;

        public GpsJitterFilter(double maxAccuracyMeters = 40.0, double maxSpeedMps = 20.0)
        {
            _maxAccuracyMeters = maxAccuracyMeters;
            _maxSpeedMps = maxSpeedMps;
        }

        public bool HasAccepted => _hasAccepted;
        public GeoCoordinate LastAccepted => _lastAccepted;

        public void Reset()
        {
            _hasAccepted = false;
            _lastAccepted = default;
        }

        public bool TryAccept(GeoCoordinate sample, double accuracyMeters, out string rejectionReason)
        {
            if (accuracyMeters > _maxAccuracyMeters)
            {
                rejectionReason = $"Accuracy {accuracyMeters:F0} m is too low";
                return false;
            }

            if (_hasAccepted)
            {
                double elapsedSeconds = (sample.TimestampUtc - _lastAccepted.TimestampUtc).TotalSeconds;
                double dt = elapsedSeconds > 0.25 ? elapsedSeconds : 0.25;
                double distance = GeoMath.HaversineDistanceMeters(_lastAccepted, sample);
                double speed = distance / dt;
                if (speed > _maxSpeedMps)
                {
                    rejectionReason = $"Rejected {speed:F1} m/s jump";
                    return false;
                }
            }

            _lastAccepted = sample;
            _hasAccepted = true;
            rejectionReason = null;
            return true;
        }
    }
}
