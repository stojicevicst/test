using System;
using System.Collections.Generic;

namespace GeoGame.Core
{
    public sealed class MockLocationProvider : ILocationProvider
    {
        private readonly List<GeoCoordinate> _waypoints = new();
        private int _currentWaypointIndex;
        private double _speedMps = 1.4;

        public GeoCoordinate CurrentLocation { get; private set; }
        public bool IsReady { get; private set; }
        public string StatusMessage => "Mock GPS";
        public double HorizontalAccuracyMeters => 1.0;

        public event Action<GeoCoordinate> OnLocationUpdated;

        public MockLocationProvider(GeoCoordinate initialCoordinate)
        {
            CurrentLocation = initialCoordinate;
            IsReady = true;
        }

        public void SetSpeed(double metersPerSecond) => _speedMps = Math.Max(0.1, metersPerSecond);

        public void SetWaypoints(IEnumerable<GeoCoordinate> waypoints)
        {
            _waypoints.Clear();
            _waypoints.AddRange(waypoints);
            _currentWaypointIndex = 0;
        }

        public void Teleport(GeoCoordinate destination)
        {
            CurrentLocation = new GeoCoordinate(destination.Latitude, destination.Longitude, DateTime.UtcNow);
            OnLocationUpdated?.Invoke(CurrentLocation);
        }

        public void Tick(double deltaTimeSeconds)
        {
            if (_waypoints.Count == 0 || !IsReady)
                return;

            GeoCoordinate target = _waypoints[_currentWaypointIndex];
            double distanceToTarget = GeoMath.HaversineDistanceMeters(CurrentLocation, target);
            double stepMeters = _speedMps * deltaTimeSeconds;

            if (distanceToTarget <= stepMeters || distanceToTarget < 0.1)
            {
                CurrentLocation = new GeoCoordinate(target.Latitude, target.Longitude, DateTime.UtcNow);
                _currentWaypointIndex = (_currentWaypointIndex + 1) % _waypoints.Count;
            }
            else
            {
                double fraction = stepMeters / distanceToTarget;
                double newLat = CurrentLocation.Latitude + ((target.Latitude - CurrentLocation.Latitude) * fraction);
                double newLon = CurrentLocation.Longitude + ((target.Longitude - CurrentLocation.Longitude) * fraction);
                CurrentLocation = new GeoCoordinate(newLat, newLon, DateTime.UtcNow);
            }

            OnLocationUpdated?.Invoke(CurrentLocation);
        }
    }
}
