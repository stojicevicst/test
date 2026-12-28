using System;
using System.Collections;
using GeoGame.Core;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace GeoGame.Services
{
    public sealed class UnityGpsLocationService : MonoBehaviour, ILocationProvider
    {
        [SerializeField] private float desiredAccuracyInMeters = 5f;
        [SerializeField] private float updateDistanceInMeters = 1f;
        [SerializeField] private float startupTimeoutSeconds = 25f;
        [SerializeField] private float permissionTimeoutSeconds = 30f;
        [SerializeField] private float maxAcceptedAccuracyMeters = 40f;
        [SerializeField] private float maxAcceptedSpeedMps = 20f;

        private GpsJitterFilter _jitterFilter;
        private double _lastTimestampProcessed;
        private bool _stopping;

        public GeoCoordinate CurrentLocation { get; private set; }
        public bool IsReady { get; private set; }
        public string StatusMessage { get; private set; } = "Waiting for GPS...";
        public double HorizontalAccuracyMeters { get; private set; } = 999.0;

        public event Action<GeoCoordinate> OnLocationUpdated;

        private void Awake()
        {
            _jitterFilter = new GpsJitterFilter(maxAcceptedAccuracyMeters, maxAcceptedSpeedMps);
        }

        private void OnEnable()
        {
            _stopping = false;
            StartCoroutine(InitializeLocationService());
        }

        private void OnDisable()
        {
            StopLocationService();
        }

        private void OnDestroy()
        {
            StopLocationService();
        }

        private void Update()
        {
            if (_stopping || Input.location.status != LocationServiceStatus.Running)
                return;

            LocationInfo data = Input.location.lastData;
            if (data.timestamp <= _lastTimestampProcessed)
                return;

            _lastTimestampProcessed = data.timestamp;
            TryPublishSample(data);
        }

        private IEnumerator InitializeLocationService()
        {
            StatusMessage = "Requesting location permission...";

#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                Permission.RequestUserPermission(Permission.CoarseLocation);

                float permissionWait = permissionTimeoutSeconds;
                while (!Permission.HasUserAuthorizedPermission(Permission.FineLocation) && permissionWait > 0f)
                {
                    yield return new WaitForSeconds(0.5f);
                    permissionWait -= 0.5f;
                }

                if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
                {
                    StatusMessage = "Location permission denied. Enable it in Android Settings.";
                    yield break;
                }
            }
#endif

            if (!Input.location.isEnabledByUser)
            {
                StatusMessage = "GPS is off. Enable location in system settings.";
                yield break;
            }

            Input.compass.enabled = true;
            Input.location.Start(desiredAccuracyInMeters, updateDistanceInMeters);
            StatusMessage = "Acquiring GPS fix...";

            float timeoutCounter = startupTimeoutSeconds;
            while (Input.location.status == LocationServiceStatus.Initializing && timeoutCounter > 0f && !_stopping)
            {
                yield return new WaitForSeconds(0.5f);
                timeoutCounter -= 0.5f;
            }

            if (_stopping)
                yield break;

            if (timeoutCounter <= 0f || Input.location.status == LocationServiceStatus.Failed)
            {
                StatusMessage = $"GPS failed ({Input.location.status}). Move outdoors and retry.";
                yield break;
            }

            LocationInfo initialData = Input.location.lastData;
            _lastTimestampProcessed = initialData.timestamp;
            TryPublishSample(initialData);
            if (!IsReady)
                StatusMessage = $"Waiting for a stable GPS fix ({HorizontalAccuracyMeters:F0} m)...";
        }

        private void TryPublishSample(LocationInfo data)
        {
            HorizontalAccuracyMeters = data.horizontalAccuracy;
            DateTime timestamp = DateTime.UnixEpoch.AddSeconds(data.timestamp);
            var sample = new GeoCoordinate(data.latitude, data.longitude, timestamp);

            if (!_jitterFilter.TryAccept(sample, data.horizontalAccuracy, out string rejection))
            {
                StatusMessage = rejection ?? "Waiting for a stable GPS fix...";
                return;
            }

            CurrentLocation = sample;
            IsReady = true;
            StatusMessage = $"GPS ready  |  accuracy {data.horizontalAccuracy:F0} m";
            OnLocationUpdated?.Invoke(CurrentLocation);
        }

        private void StopLocationService()
        {
            _stopping = true;
            if (Input.location.status == LocationServiceStatus.Running ||
                Input.location.status == LocationServiceStatus.Initializing)
            {
                Input.location.Stop();
            }

            IsReady = false;
        }
    }
}
