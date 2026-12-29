using System.Collections;
using System.Collections.Generic;
using GeoGame.Core;
using GeoGame.Services;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GeoGame.Bootstrap
{
    public sealed class GeolocationGameController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private bool useMockInEditor = true;
        [SerializeField] private double encounterInteractionRadiusMeters = 30.0;
        [SerializeField] private float cooldownSeconds = 3f;
        [SerializeField] private float mockWalkSpeedMps = 8f;
        [SerializeField] private float nearbySpawnEastMeters = 8f;
        [SerializeField] private float nearbySpawnNorthMeters = 24f;

        [Header("Editor Mock Spawns")]
        [SerializeField] private double testSpawnLatitude = 37.774929;
        [SerializeField] private double testSpawnLongitude = -122.419416;

        private ILocationProvider _locationProvider;
        private MockLocationProvider _mockProvider;
        private UnityGpsLocationService _gpsService;
        private EncounterStateMachine _stateMachine;
        private Inventory _inventory;
        private OriginLock _originLock;
        private GeoCoordinate _originCoordinate;
        private GeoCoordinate _testSpawnCoordinate;
        private GeoCoordinate _lastTrackedLocation;
        private bool _originInitialized;
        private bool _hasTrackedLocation;

        private Transform _playerMarker;
        private Transform _spawnMarker;
        private Camera _camera;
        private OsmTileMap _map;
        private LineRenderer _trail;
        private readonly List<Vector3> _trailPoints = new();
        private readonly List<RectTransform> _minimapTrailDots = new();

        private Text _statusText;
        private Text _inventoryText;
        private Text _resultText;
        private Text _movementText;
        private Text _encounterLabel;
        private Text _waitingText;
        private Text _attributionText;
        private GameObject _encounterPanel;
        private GameObject _waitingPanel;
        private GameObject _retryButton;
        private RectTransform _minimapPlayer;
        private RectTransform _minimapSpawn;
        private Sprite _uiSprite;

        private bool _resolvingEncounter;
        private bool _awaitingExitFromSpawn;
        private string _lastResult = "Walk toward the yellow spawn";
        private double _distanceWalkedMeters;
        private float _displayedSpeedMps;

        public EncounterStateMachine StateMachine => _stateMachine;
        public Inventory Inventory => _inventory;
        public ILocationProvider LocationProvider => _locationProvider;

        private void Awake()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = true;

            _stateMachine = new EncounterStateMachine();
            _inventory = new Inventory();
            _originLock = new OriginLock();
            _stateMachine.OnStateChanged += HandleStateChanged;
            _testSpawnCoordinate = new GeoCoordinate(testSpawnLatitude, testSpawnLongitude);
            _originCoordinate = new GeoCoordinate(37.774500, -122.419000);

            BuildWorld();
            BuildUi();
            BindLocationProvider();
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (_mockProvider != null &&
                (_stateMachine.CurrentState == EncounterState.Overworld ||
                 _stateMachine.CurrentState == EncounterState.Cooldown))
            {
                _mockProvider.Tick(Time.deltaTime);
            }
#endif
            FollowPlayer();
            FaceCompass();
            RefreshHud(_locationProvider != null ? _locationProvider.CurrentLocation : _originCoordinate);
            RefreshWaitingOverlay();
        }

        private void BindLocationProvider()
        {
#if UNITY_EDITOR
            if (useMockInEditor)
            {
                _originInitialized = true;
                _mockProvider = new MockLocationProvider(_originCoordinate);
                _mockProvider.SetSpeed(mockWalkSpeedMps);
                _mockProvider.SetWaypoints(new[]
                {
                    _originCoordinate,
                    new GeoCoordinate(37.774700, -122.419200),
                    new GeoCoordinate(37.774929, -122.419416),
                    new GeoCoordinate(37.775400, -122.419900),
                    new GeoCoordinate(37.774500, -122.419000)
                });
                _locationProvider = _mockProvider;
            }
            else
            {
                _gpsService = gameObject.AddComponent<UnityGpsLocationService>();
                _locationProvider = _gpsService;
            }
#else
            _gpsService = gameObject.AddComponent<UnityGpsLocationService>();
            _locationProvider = _gpsService;
#endif
            _locationProvider.OnLocationUpdated += HandleLocationUpdated;
            if (_locationProvider.IsReady)
                HandleLocationUpdated(_locationProvider.CurrentLocation);

            if (_spawnMarker != null)
                _spawnMarker.gameObject.SetActive(_originInitialized);
        }

        private void HandleLocationUpdated(GeoCoordinate location)
        {
            if (_locationProvider == null || !_locationProvider.IsReady)
                return;

            if (_mockProvider == null)
            {
                bool allowRelock = _originInitialized &&
                    _stateMachine.CurrentState == EncounterState.Overworld &&
                    _distanceWalkedMeters < 15.0 &&
                    GeoMath.HaversineDistanceMeters(_originCoordinate, location) < 40.0;

                if (_originLock.TryUpdate(
                        location,
                        _locationProvider.HorizontalAccuracyMeters,
                        allowRelock,
                        out bool relocked))
                {
                    ApplyOriginLock(_originLock.Origin, relocked);
                }
            }
            else if (!_originInitialized)
            {
                ApplyOriginLock(location, relocked: false);
            }

            if (_hasTrackedLocation)
            {
                double step = GeoMath.HaversineDistanceMeters(_lastTrackedLocation, location);
                if (step < 50.0)
                    _distanceWalkedMeters += step;

                double dt = (location.TimestampUtc - _lastTrackedLocation.TimestampUtc).TotalSeconds;
                if (dt > 0.2)
                    _displayedSpeedMps = (float)(step / dt);
            }

            _lastTrackedLocation = location;
            _hasTrackedLocation = true;
            UpdateMarker(_playerMarker, location, 0.6f);
            if (_map != null)
            {
                if (!_map.HasOrigin)
                    _map.SetOrigin(_originCoordinate);
                _map.SetView(location);
            }
            AppendTrail(_playerMarker != null ? _playerMarker.position : Vector3.zero);
            RefreshMinimap();

            if (_stateMachine.CurrentState != EncounterState.Overworld)
                return;

            double distance = GeoMath.HaversineDistanceMeters(location, _testSpawnCoordinate);
            if (_awaitingExitFromSpawn)
            {
                if (distance > encounterInteractionRadiusMeters)
                    _awaitingExitFromSpawn = false;
                return;
            }

            if (distance > encounterInteractionRadiusMeters)
                return;

            bool started = _stateMachine.TryStartEncounter(
                "mock_spawn_001",
                location,
                _testSpawnCoordinate,
                encounterInteractionRadiusMeters);

            if (!started)
                return;

            Debug.Log("[GameController] Spawn triggered within range. Starting encounter...");
            _stateMachine.ConfirmEncounterReady();
        }

        private void HandleStateChanged(EncounterState from, EncounterState to)
        {
            Debug.Log($"[GameController] State Transition: {from} -> {to}");
            if (_encounterPanel != null)
                _encounterPanel.SetActive(to == EncounterState.InEncounter);

            if (_encounterLabel != null)
            {
                _encounterLabel.text = to == EncounterState.Resolving
                    ? "Resolving encounter..."
                    : "Encounter started";
            }
        }

        public void CaptureEncounter()
        {
            if (_resolvingEncounter || !_stateMachine.SubmitAction())
                return;

            StartCoroutine(ResolveEncounter(true));
        }

        public void FleeEncounter()
        {
            if (_resolvingEncounter || !_stateMachine.SubmitAction())
                return;

            StartCoroutine(ResolveEncounter(false));
        }

        private IEnumerator ResolveEncounter(bool caught)
        {
            _resolvingEncounter = true;
            yield return new WaitForSeconds(0.4f);

            if (caught)
                _inventory.Add(_stateMachine.ActiveSpawnId ?? "unknown_spawn");

            _stateMachine.CompleteResolution(caught);
            _lastResult = caught
                ? $"Captured {_stateMachine.ActiveSpawnId}. Inventory={_inventory.Count}"
                : "Fled the encounter. No reward.";
            Debug.Log(caught
                ? $"[GameController] Captured spawn. Inventory={_inventory.Count}"
                : "[GameController] Fled encounter.");

            yield return new WaitForSeconds(cooldownSeconds);
            _awaitingExitFromSpawn = true;
            _stateMachine.ResetToOverworld();
            _resolvingEncounter = false;
        }

        private void BuildWorld()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                _camera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
                cameraObject.AddComponent<AudioListener>();
            }

            _camera.orthographic = true;
            _camera.orthographicSize = 90f;
            _camera.transform.position = new Vector3(0f, 200f, 0f);
            _camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var mapObject = new GameObject("OsmTileMap");
            _map = mapObject.AddComponent<OsmTileMap>();
            _playerMarker = CreatePrimitive("Player", PrimitiveType.Capsule, Vector3.zero, new Vector3(2.2f, 2.2f, 2.2f), new Color(0.2f, 0.55f, 0.95f)).transform;
            _spawnMarker = CreatePrimitive("Spawn", PrimitiveType.Sphere, Vector3.zero, new Vector3(3.2f, 3.2f, 3.2f), new Color(0.95f, 0.75f, 0.15f)).transform;
            UpdateMarker(_spawnMarker, _testSpawnCoordinate, 0.7f);
            BuildTrail();

            var light = FindAnyObjectByType<Light>();
            if (light == null)
            {
                var lightObject = new GameObject("Directional Light");
                light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
            }

            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private void BuildTrail()
        {
            var trailObject = new GameObject("MovementTrail");
            _trail = trailObject.AddComponent<LineRenderer>();
            _trail.positionCount = 0;
            _trail.loop = false;
            _trail.useWorldSpace = true;
            _trail.widthMultiplier = 1.4f;
            _trail.numCapVertices = 4;
            _trail.numCornerVertices = 4;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;

            _trail.material = CreateRuntimeMaterial(
                "TrailUnlit",
                new Color(0.15f, 0.95f, 1f, 1f),
                "Universal Render Pipeline/Unlit");
            _trail.startColor = new Color(0.15f, 0.95f, 1f, 1f);
            _trail.endColor = new Color(0.15f, 0.95f, 1f, 0.2f);
        }

        private void BuildUi()
        {
            _uiSprite = CreateWhiteSprite();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem");
                eventSystem.AddComponent<EventSystem>();
                eventSystem.AddComponent<InputSystemUIInputModule>();
            }

            var canvasObject = new GameObject("GameHud");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.6f;
            canvasObject.AddComponent<GraphicRaycaster>();

            _statusText = CreateHudDebugText(canvasObject.transform, "StatusText", new Vector2(24f, -24f), TextAnchor.UpperLeft, 28, new Vector2(720f, 80f));
            _inventoryText = CreateHudDebugText(canvasObject.transform, "InventoryText", new Vector2(24f, -108f), TextAnchor.UpperLeft, 24, new Vector2(720f, 40f));
            _resultText = CreateHudDebugText(canvasObject.transform, "ResultText", new Vector2(24f, -152f), TextAnchor.UpperLeft, 24, new Vector2(720f, 40f));
            _movementText = CreateHudDebugText(canvasObject.transform, "MovementText", new Vector2(24f, -200f), TextAnchor.UpperLeft, 24, new Vector2(720f, 90f));

            BuildMinimap(canvasObject.transform);
            BuildWaitingPanel(canvasObject.transform);
            BuildAttribution(canvasObject.transform);

            _encounterPanel = new GameObject("EncounterPanel");
            _encounterPanel.transform.SetParent(canvasObject.transform, false);
            var panelRect = _encounterPanel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 48f);
            panelRect.sizeDelta = new Vector2(640f, 180f);
            var panelImage = _encounterPanel.AddComponent<Image>();
            panelImage.sprite = _uiSprite;
            panelImage.color = new Color(0.08f, 0.1f, 0.14f, 0.92f);

            _encounterLabel = CreateText(_encounterPanel.transform, "EncounterLabel", new Vector2(0f, -20f), TextAnchor.UpperCenter, 28, new Vector2(600f, 48f));
            _encounterLabel.text = "Encounter started";
            CreateButton(_encounterPanel.transform, "CaptureButton", "Capture", new Vector2(-130f, 28f), CaptureEncounter);
            CreateButton(_encounterPanel.transform, "FleeButton", "Flee", new Vector2(130f, 28f), FleeEncounter);
            _encounterPanel.SetActive(false);
        }

        private void BuildWaitingPanel(Transform canvas)
        {
            _waitingPanel = new GameObject("GpsWaitingPanel");
            _waitingPanel.transform.SetParent(canvas, false);
            var rect = _waitingPanel.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = _waitingPanel.AddComponent<Image>();
            image.sprite = _uiSprite;
            image.color = new Color(0.05f, 0.07f, 0.1f, 0.72f);
            _waitingText = CreateText(_waitingPanel.transform, "WaitingText", Vector2.zero, TextAnchor.MiddleCenter, 32, new Vector2(860f, 220f));
            var waitingRect = _waitingText.rectTransform;
            waitingRect.anchorMin = new Vector2(0.5f, 0.5f);
            waitingRect.anchorMax = new Vector2(0.5f, 0.5f);
            waitingRect.pivot = new Vector2(0.5f, 0.5f);
            waitingRect.anchoredPosition = Vector2.zero;

            _retryButton = new GameObject("GpsRetryButton");
            _retryButton.transform.SetParent(_waitingPanel.transform, false);
            var retryRect = _retryButton.AddComponent<RectTransform>();
            retryRect.anchorMin = new Vector2(0.5f, 0.5f);
            retryRect.anchorMax = new Vector2(0.5f, 0.5f);
            retryRect.pivot = new Vector2(0.5f, 0.5f);
            retryRect.anchoredPosition = new Vector2(0f, -160f);
            retryRect.sizeDelta = new Vector2(280f, 72f);
            var retryImage = _retryButton.AddComponent<Image>();
            retryImage.sprite = _uiSprite;
            retryImage.color = new Color(0.18f, 0.42f, 0.78f, 1f);
            var retry = _retryButton.AddComponent<Button>();
            retry.targetGraphic = retryImage;
            retry.onClick.AddListener(RetryGps);
            var retryLabel = CreateText(_retryButton.transform, "Label", Vector2.zero, TextAnchor.MiddleCenter, 28, Vector2.zero);
            var retryLabelRect = retryLabel.rectTransform;
            retryLabelRect.anchorMin = Vector2.zero;
            retryLabelRect.anchorMax = Vector2.one;
            retryLabelRect.pivot = new Vector2(0.5f, 0.5f);
            retryLabelRect.offsetMin = Vector2.zero;
            retryLabelRect.offsetMax = Vector2.zero;
            retryLabel.text = "Retry GPS";
            _retryButton.SetActive(false);

            _waitingPanel.SetActive(false);
        }

        private void BuildAttribution(Transform canvas)
        {
            _attributionText = CreateHudDebugText(
                canvas,
                "AttributionText",
                new Vector2(24f, 24f),
                TextAnchor.LowerLeft,
                18,
                new Vector2(900f, 36f));
            _attributionText.alignment = TextAnchor.LowerLeft;
            _attributionText.text = "© OpenStreetMap contributors  ·  Esri World Street Map";
        }

        private void RetryGps()
        {
            _gpsService?.Retry();
        }

        private void ApplyOriginLock(GeoCoordinate origin, bool relocked)
        {
            _originCoordinate = origin;
            _originInitialized = true;
            _testSpawnCoordinate = GeoProjection.OffsetMeters(
                origin,
                nearbySpawnEastMeters,
                nearbySpawnNorthMeters);
            UpdateMarker(_spawnMarker, _testSpawnCoordinate, 0.7f);
            if (_spawnMarker != null)
                _spawnMarker.gameObject.SetActive(true);

            if (_map != null)
                _map.SetOrigin(_originCoordinate);

            if (relocked)
            {
                _trailPoints.Clear();
                if (_trail != null)
                    _trail.positionCount = 0;
                _hasTrackedLocation = false;
                _distanceWalkedMeters = 0;
                _lastResult = "GPS improved. Spawn reset ~25 m ahead";
            }
            else
            {
                _lastResult = "Walk toward the yellow spawn (~25 m ahead)";
            }
        }

        private void BuildMinimap(Transform canvas)
        {
            var map = new GameObject("Minimap");
            map.transform.SetParent(canvas, false);
            var mapRect = map.AddComponent<RectTransform>();
            mapRect.anchorMin = new Vector2(1f, 1f);
            mapRect.anchorMax = new Vector2(1f, 1f);
            mapRect.pivot = new Vector2(1f, 1f);
            mapRect.anchoredPosition = new Vector2(-24f, -24f);
            mapRect.sizeDelta = new Vector2(280f, 280f);
            var background = map.AddComponent<Image>();
            background.sprite = _uiSprite;
            background.color = new Color(0.08f, 0.16f, 0.1f, 0.88f);

            var title = CreateText(map.transform, "MinimapTitle", new Vector2(12f, -8f), TextAnchor.UpperLeft, 20, new Vector2(250f, 28f));
            title.text = "Movement";
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(0f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);

            _minimapSpawn = CreateMinimapDot(map.transform, "MinimapSpawn", new Color(0.95f, 0.75f, 0.15f, 1f), 18f);
            for (int i = 0; i < 48; i++)
                _minimapTrailDots.Add(CreateMinimapDot(map.transform, $"TrailDot{i}", new Color(0.2f, 0.9f, 1f, 0.7f), 8f));
            _minimapPlayer = CreateMinimapDot(map.transform, "MinimapPlayer", new Color(0.2f, 0.55f, 0.95f, 1f), 22f);
            _minimapPlayer.anchoredPosition = Vector2.zero;
        }

        private void RefreshHud(GeoCoordinate location)
        {
            if (_statusText == null || _locationProvider == null)
                return;

            double distance = _originInitialized
                ? GeoMath.HaversineDistanceMeters(location, _testSpawnCoordinate)
                : 0.0;
            string coords = _locationProvider.IsReady ? location.ToString() : "no fix yet";
            _statusText.text = $"{_stateMachine.CurrentState}\n{_locationProvider.StatusMessage}\n{coords}";
            _inventoryText.text = _inventory.Count == 0
                ? "Inventory: empty"
                : $"Inventory: {_inventory.Count} ({string.Join(", ", _inventory.Items)})";
            if (_resultText != null)
                _resultText.text = _lastResult;
            if (_movementText != null)
            {
                string spawnLine = _originInitialized
                    ? $"{distance:F1} m to spawn"
                    : "spawn waiting for GPS";
                string mapLine = _map != null ? _map.StatusMessage : "map off";
                _movementText.text =
                    $"Moved {_distanceWalkedMeters:F1} m   |   {_displayedSpeedMps:F1} m/s\n" +
                    $"{spawnLine}   |   accuracy {_locationProvider.HorizontalAccuracyMeters:F0} m\n" +
                    mapLine;
            }
        }

        private void RefreshWaitingOverlay()
        {
            if (_waitingPanel == null || _locationProvider == null)
                return;

            bool waiting = !_locationProvider.IsReady;
            _waitingPanel.SetActive(waiting);
            if (waiting && _waitingText != null)
            {
                _waitingText.text = _locationProvider.StatusMessage +
                    "\nKeep the phone outdoors with GPS on.";
            }

            if (_retryButton != null)
            {
                bool canRetry = waiting && _gpsService != null && _gpsService.CanRetry;
                _retryButton.SetActive(canRetry);
            }
        }

        private void RefreshMinimap()
        {
            if (_minimapPlayer == null || _playerMarker == null)
                return;

            const float rangeMeters = 80f;
            const float mapRadius = 118f;
            float scale = mapRadius / rangeMeters;

            _minimapPlayer.anchoredPosition = Vector2.zero;

            if (_minimapSpawn != null && _spawnMarker != null && _spawnMarker.gameObject.activeInHierarchy)
            {
                Vector3 delta = _spawnMarker.position - _playerMarker.position;
                _minimapSpawn.anchoredPosition = ClampToMinimap(new Vector2(delta.x, delta.z) * scale, mapRadius);
            }

            int start = Mathf.Max(0, _trailPoints.Count - _minimapTrailDots.Count);
            for (int i = 0; i < _minimapTrailDots.Count; i++)
            {
                int trailIndex = start + i;
                bool visible = trailIndex < _trailPoints.Count;
                _minimapTrailDots[i].gameObject.SetActive(visible);
                if (!visible)
                    continue;

                Vector3 delta = _trailPoints[trailIndex] - _playerMarker.position;
                _minimapTrailDots[i].anchoredPosition = ClampToMinimap(new Vector2(delta.x, delta.z) * scale, mapRadius);
            }
        }

        private void AppendTrail(Vector3 worldPosition)
        {
            if (_trail == null)
                return;

            worldPosition.y = 0.2f;
            if (_trailPoints.Count > 0 && Vector3.Distance(_trailPoints[_trailPoints.Count - 1], worldPosition) < 1.2f)
                return;

            _trailPoints.Add(worldPosition);
            if (_trailPoints.Count > 180)
                _trailPoints.RemoveAt(0);

            _trail.positionCount = _trailPoints.Count;
            _trail.SetPositions(_trailPoints.ToArray());
        }

        private void FollowPlayer()
        {
            if (_camera == null || _playerMarker == null || !_originInitialized)
                return;

            Vector3 target = _playerMarker.position + new Vector3(0f, 200f, 0f);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target, Time.deltaTime * 3f);
            _camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _camera.orthographic = true;
            _camera.orthographicSize = 90f;
        }

        private void FaceCompass()
        {
            if (_playerMarker == null || !Input.compass.enabled)
                return;

            float heading = Input.compass.trueHeading;
            if (float.IsNaN(heading) || heading < 0f)
                return;

            _playerMarker.rotation = Quaternion.Euler(0f, heading, 0f);
        }

        private void UpdateMarker(Transform marker, GeoCoordinate coordinate, float height)
        {
            if (marker == null)
                return;

            GeoProjection.ToLocalMeters(_originCoordinate, coordinate, out double east, out double north);
            marker.position = new Vector3((float)east, height, (float)north);
        }

        private static Vector2 ClampToMinimap(Vector2 position, float radius)
        {
            if (position.magnitude <= radius)
                return position;
            return position.normalized * radius;
        }

        private static GameObject CreatePrimitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.material = CreateRuntimeMaterial(
                "MarkerLit",
                color,
                "Universal Render Pipeline/Lit");
            return go;
        }

        private static Material CreateRuntimeMaterial(string resourceName, Color color, string fallbackShaderName)
        {
            Material template = Resources.Load<Material>(resourceName);
            Material material;
            if (template != null)
            {
                material = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find(fallbackShaderName) ??
                                Shader.Find("Sprites/Default") ??
                                Shader.Find("Unlit/Color");
                material = new Material(shader);
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            material.color = color;
            return material;
        }

        private static Sprite CreateWhiteSprite()
        {
            var texture = Texture2D.whiteTexture;
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 1f);
        }

        private static Text CreateText(Transform parent, string name, Vector2 anchoredPosition, TextAnchor anchor, int fontSize, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            Vector2 pivot = AnchorFromText(anchor);
            rect.anchorMin = pivot;
            rect.anchorMax = pivot;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Text CreateHudDebugText(Transform parent, string name, Vector2 anchoredPosition, TextAnchor anchor, int fontSize, Vector2 size)
        {
            Text text = CreateText(parent, name, anchoredPosition, anchor, fontSize, size);
            text.color = new Color(1f, 0.92f, 0.2f, 1f);
            text.fontStyle = FontStyle.Bold;

            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.05f, 0.06f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        private static Vector2 AnchorFromText(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperCenter:
                    return new Vector2(0.5f, 1f);
                case TextAnchor.MiddleCenter:
                    return new Vector2(0.5f, 0.5f);
                case TextAnchor.LowerCenter:
                    return new Vector2(0.5f, 0f);
                case TextAnchor.LowerLeft:
                    return new Vector2(0f, 0f);
                default:
                    return new Vector2(0f, 1f);
            }
        }

        private void CreateButton(Transform parent, string name, string label, Vector2 anchoredPosition, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(220f, 64f);

            var image = go.AddComponent<Image>();
            image.sprite = _uiSprite;
            image.color = new Color(0.18f, 0.42f, 0.78f, 1f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var text = CreateText(go.transform, "Label", Vector2.zero, TextAnchor.MiddleCenter, 26, Vector2.zero);
            var textRect = text.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            text.text = label;
        }

        private RectTransform CreateMinimapDot(Transform parent, string name, Color color, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            var image = go.AddComponent<Image>();
            image.sprite = _uiSprite;
            image.color = color;
            return rect;
        }

        private void OnDestroy()
        {
            if (_locationProvider != null)
                _locationProvider.OnLocationUpdated -= HandleLocationUpdated;

            if (_stateMachine != null)
                _stateMachine.OnStateChanged -= HandleStateChanged;
        }
    }
}
