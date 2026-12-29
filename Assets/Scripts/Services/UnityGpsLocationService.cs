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
        [SerializeField] private float coarseMaxAcceptedAccuracyMeters = 80f;
        [SerializeField] private float maxAcceptedSpeedMps = 20f;
        [SerializeField] private float autoRetrySeconds = 8f;

        private GpsJitterFilter _jitterFilter;
        private double _lastTimestampProcessed;
        private bool _stopping;
        private bool _retryRequested;
        private bool _waitingForRetry;
        private bool _usingCoarseOnly;
        private Coroutine _runRoutine;

        public GeoCoordinate CurrentLocation { get; private set; }
        public bool IsReady { get; private set; }
        public bool CanRetry => !_stopping && !IsReady && _waitingForRetry;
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
            if (_runRoutine != null)
                StopCoroutine(_runRoutine);
            _runRoutine = StartCoroutine(RunLocationService());
        }

        private void OnDisable()
        {
            StopLocationService();
        }

        private void OnDestroy()
        {
            StopLocationService();
        }

        public void Retry()
        {
            if (_stopping)
                return;

            _retryRequested = true;
        }

        private void Update()
        {
            if (_stopping || !IsReady || Input.location.status != LocationServiceStatus.Running)
                return;

            LocationInfo data = Input.location.lastData;
            if (data.timestamp <= _lastTimestampProcessed)
                return;

            _lastTimestampProcessed = data.timestamp;
            TryPublishSample(data);
        }

        private IEnumerator RunLocationService()
        {
            while (!_stopping)
            {
                yield return InitializeLocationService();
                if (_stopping)
                    yield break;

                if (IsReady)
                {
                    while (!_stopping && Input.location.status == LocationServiceStatus.Running)
                        yield return new WaitForSeconds(1f);

                    if (_stopping)
                        yield break;

                    IsReady = false;
                    StatusMessage = "GPS lost. Retrying...";
                }

                yield return WaitForRetry();
                StopLocationHardware();
                _jitterFilter.Reset();
                _lastTimestampProcessed = 0;
            }
        }

        private IEnumerator WaitForRetry()
        {
            _waitingForRetry = true;
            _retryRequested = false;
            float remaining = autoRetrySeconds;
            StatusMessage = string.IsNullOrEmpty(StatusMessage)
                ? "GPS unavailable. Tap Retry."
                : StatusMessage + " Tap Retry.";

            while (!_stopping && !_retryRequested && remaining > 0f)
            {
                remaining -= 0.5f;
                yield return new WaitForSeconds(0.5f);
            }

            _waitingForRetry = false;
        }

        private IEnumerator InitializeLocationService()
        {
            IsReady = false;
            StatusMessage = "Requesting location permission...";

#if UNITY_ANDROID
            if (!HasLocationPermission())
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                Permission.RequestUserPermission(Permission.CoarseLocation);

                float permissionWait = permissionTimeoutSeconds;
                while (!HasLocationPermission() && permissionWait > 0f && !_stopping)
                {
                    yield return new WaitForSeconds(0.5f);
                    permissionWait -= 0.5f;
                }

                if (_stopping)
                    yield break;

                if (!HasLocationPermission())
                {
                    StatusMessage = "Location permission denied. Enable it in Android Settings.";
                    yield break;
                }
            }

            _usingCoarseOnly = !Permission.HasUserAuthorizedPermission(Permission.FineLocation) &&
                               Permission.HasUserAuthorizedPermission(Permission.CoarseLocation);
#else
            _usingCoarseOnly = false;
#endif

            float accuracyCap = _usingCoarseOnly ? coarseMaxAcceptedAccuracyMeters : maxAcceptedAccuracyMeters;
            _jitterFilter = new GpsJitterFilter(accuracyCap, maxAcceptedSpeedMps);

            if (!Input.location.isEnabledByUser)
            {
                StatusMessage = "GPS is off. Enable location in system settings.";
                yield break;
            }

            Input.compass.enabled = true;
            Input.location.Start(desiredAccuracyInMeters, updateDistanceInMeters);
            StatusMessage = _usingCoarseOnly
                ? "Acquiring coarse location fix..."
                : "Acquiring GPS fix...";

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

            float settleWait = startupTimeoutSeconds;
            while (!IsReady && !_stopping && settleWait > 0f &&
                   Input.location.status == LocationServiceStatus.Running)
            {
                LocationInfo data = Input.location.lastData;
                if (data.timestamp > _lastTimestampProcessed)
                {
                    _lastTimestampProcessed = data.timestamp;
                    TryPublishSample(data);
                }

                if (IsReady)
                    yield break;

                settleWait -= 0.5f;
                yield return new WaitForSeconds(0.5f);
            }

            if (!IsReady && !_stopping)
                StatusMessage = "No stable GPS fix yet. Move outdoors and retry.";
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
            StatusMessage = _usingCoarseOnly
                ? $"Coarse location ready  |  accuracy {data.horizontalAccuracy:F0} m"
                : $"GPS ready  |  accuracy {data.horizontalAccuracy:F0} m";
            OnLocationUpdated?.Invoke(CurrentLocation);
        }

        private void StopLocationService()
        {
            _stopping = true;
            _waitingForRetry = false;
            if (_runRoutine != null)
            {
                StopCoroutine(_runRoutine);
                _runRoutine = null;
            }

            StopLocationHardware();
            IsReady = false;
        }

        private static void StopLocationHardware()
        {
            if (Input.location.status == LocationServiceStatus.Running ||
                Input.location.status == LocationServiceStatus.Initializing)
            {
                Input.location.Stop();
            }
        }

#if UNITY_ANDROID
        private static bool HasLocationPermission()
        {
            return Permission.HasUserAuthorizedPermission(Permission.FineLocation) ||
                   Permission.HasUserAuthorizedPermission(Permission.CoarseLocation);
        }
#endif
    }
}
