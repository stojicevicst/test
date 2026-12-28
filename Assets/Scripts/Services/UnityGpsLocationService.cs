using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace GeoGame.Services
{
    public sealed class UnityGpsLocationService : MonoBehaviour, Core.ILocationProvider
    {
        [SerializeField] private float desiredAccuracyInMeters = 5f;
        [SerializeField] private float updateDistanceInMeters = 2f;
        [SerializeField] private float startupTimeoutSeconds = 20f;

        private double _lastTimestampProcessed;

        public Core.GeoCoordinate CurrentLocation { get; private set; }
        public bool IsReady { get; private set; }

        public event Action<Core.GeoCoordinate> OnLocationUpdated;

        private void OnEnable()
        {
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
            if (!IsReady || Input.location.status != LocationServiceStatus.Running)
                return;

            LocationInfo data = Input.location.lastData;
            if (data.timestamp > _lastTimestampProcessed)
            {
                _lastTimestampProcessed = data.timestamp;
                DateTime timestamp = DateTime.UnixEpoch.AddSeconds(data.timestamp);
                CurrentLocation = new Core.GeoCoordinate(data.latitude, data.longitude, timestamp);
                OnLocationUpdated?.Invoke(CurrentLocation);
            }
        }

        private IEnumerator InitializeLocationService()
        {
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                yield return new WaitUntil(() => Permission.HasUserAuthorizedPermission(Permission.FineLocation));
            }
#endif

            if (!Input.location.isEnabledByUser)
            {
                Debug.LogWarning("[UnityGps] Location disabled by user system settings.");
                yield break;
            }

            Input.location.Start(desiredAccuracyInMeters, updateDistanceInMeters);

            float timeoutCounter = startupTimeoutSeconds;
            while (Input.location.status == LocationServiceStatus.Initializing && timeoutCounter > 0f)
            {
                yield return new WaitForSeconds(0.5f);
                timeoutCounter -= 0.5f;
            }

            if (timeoutCounter <= 0f || Input.location.status == LocationServiceStatus.Failed)
            {
                Debug.LogError($"[UnityGps] Init failed. Status: {Input.location.status}");
                yield break;
            }

            LocationInfo initialData = Input.location.lastData;
            _lastTimestampProcessed = initialData.timestamp;
            CurrentLocation = new Core.GeoCoordinate(
                initialData.latitude,
                initialData.longitude,
                DateTime.UnixEpoch.AddSeconds(initialData.timestamp));

            IsReady = true;
            OnLocationUpdated?.Invoke(CurrentLocation);
        }

        private void StopLocationService()
        {
            if (Input.location.status == LocationServiceStatus.Running ||
                Input.location.status == LocationServiceStatus.Initializing)
            {
                Input.location.Stop();
            }

            IsReady = false;
        }
    }
}
