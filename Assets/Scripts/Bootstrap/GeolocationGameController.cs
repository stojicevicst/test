using System.Collections;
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

        [Header("Editor Mock Spawns")]
        [SerializeField] private double testSpawnLatitude = 37.774929;
        [SerializeField] private double testSpawnLongitude = -122.419416;

        private ILocationProvider _locationProvider;
        private MockLocationProvider _mockProvider;
        private EncounterStateMachine _stateMachine;
        private Inventory _inventory;
        private GeoCoordinate _originCoordinate;
        private GeoCoordinate _testSpawnCoordinate;

        private Transform _playerMarker;
        private Transform _spawnMarker;
        private Camera _camera;
        private Text _statusText;
        private Text _inventoryText;
        private Text _resultText;
        private Text _encounterLabel;
        private GameObject _encounterPanel;
        private bool _resolvingEncounter;
        private bool _awaitingExitFromSpawn;
        private string _lastResult = "Walk toward the yellow spawn";

        public EncounterStateMachine StateMachine => _stateMachine;
        public Inventory Inventory => _inventory;
        public ILocationProvider LocationProvider => _locationProvider;

        private void Awake()
        {
            _stateMachine = new EncounterStateMachine();
            _inventory = new Inventory();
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
        }

        private void BindLocationProvider()
        {
#if UNITY_EDITOR
            if (useMockInEditor)
            {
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
                _locationProvider = gameObject.AddComponent<UnityGpsLocationService>();
            }
#else
            _locationProvider = gameObject.AddComponent<UnityGpsLocationService>();
#endif
            _locationProvider.OnLocationUpdated += HandleLocationUpdated;
            HandleLocationUpdated(_locationProvider.CurrentLocation);
        }

        private void HandleLocationUpdated(GeoCoordinate location)
        {
            UpdateMarker(_playerMarker, location, 0.6f);
            RefreshHud(location);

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

            RefreshHud(_locationProvider != null ? _locationProvider.CurrentLocation : _originCoordinate);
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

            _camera.transform.position = new Vector3(0f, 28f, -18f);
            _camera.transform.LookAt(Vector3.zero);

            CreatePrimitive("Ground", PrimitiveType.Plane, Vector3.zero, new Vector3(40f, 1f, 40f), new Color(0.22f, 0.38f, 0.24f));
            _playerMarker = CreatePrimitive("Player", PrimitiveType.Capsule, Vector3.zero, new Vector3(0.8f, 0.8f, 0.8f), new Color(0.2f, 0.55f, 0.95f)).transform;
            _spawnMarker = CreatePrimitive("Spawn", PrimitiveType.Sphere, Vector3.zero, new Vector3(1.4f, 1.4f, 1.4f), new Color(0.95f, 0.75f, 0.15f)).transform;
            UpdateMarker(_spawnMarker, _testSpawnCoordinate, 0.7f);

            var light = FindAnyObjectByType<Light>();
            if (light == null)
            {
                var lightObject = new GameObject("Directional Light");
                light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
            }

            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private void BuildUi()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem");
                eventSystem.AddComponent<EventSystem>();
                eventSystem.AddComponent<InputSystemUIInputModule>();
            }

            var canvasObject = new GameObject("GameHud");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasObject.AddComponent<GraphicRaycaster>();

            _statusText = CreateText(canvasObject.transform, "StatusText", new Vector2(16f, -16f), TextAnchor.UpperLeft, 20);
            _inventoryText = CreateText(canvasObject.transform, "InventoryText", new Vector2(16f, -48f), TextAnchor.UpperLeft, 18);
            _resultText = CreateText(canvasObject.transform, "ResultText", new Vector2(16f, -80f), TextAnchor.UpperLeft, 18);

            _encounterPanel = new GameObject("EncounterPanel");
            _encounterPanel.transform.SetParent(canvasObject.transform, false);
            var panelRect = _encounterPanel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 24f);
            panelRect.sizeDelta = new Vector2(420f, 120f);
            var panelImage = _encounterPanel.AddComponent<Image>();
            panelImage.color = new Color(0.08f, 0.1f, 0.14f, 0.88f);

            _encounterLabel = CreateText(_encounterPanel.transform, "EncounterLabel", new Vector2(0f, -16f), TextAnchor.UpperCenter, 20);
            _encounterLabel.text = "Encounter started";
            CreateButton(_encounterPanel.transform, "CaptureButton", "Capture", new Vector2(-90f, 24f), CaptureEncounter);
            CreateButton(_encounterPanel.transform, "FleeButton", "Flee", new Vector2(90f, 24f), FleeEncounter);
            _encounterPanel.SetActive(false);
        }

        private void RefreshHud(GeoCoordinate location)
        {
            if (_statusText == null)
                return;

            double distance = GeoMath.HaversineDistanceMeters(location, _testSpawnCoordinate);
            _statusText.text = $"{_stateMachine.CurrentState}  |  {distance:F1} m to spawn  |  {location}";
            _inventoryText.text = _inventory.Count == 0
                ? "Inventory: empty"
                : $"Inventory: {_inventory.Count} ({string.Join(", ", _inventory.Items)})";
            if (_resultText != null)
                _resultText.text = _lastResult;
        }

        private void FollowPlayer()
        {
            if (_camera == null || _playerMarker == null)
                return;

            Vector3 target = _playerMarker.position + new Vector3(0f, 28f, -18f);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target, Time.deltaTime * 3f);
            _camera.transform.LookAt(_playerMarker.position);
        }

        private void UpdateMarker(Transform marker, GeoCoordinate coordinate, float height)
        {
            if (marker == null)
                return;

            GeoProjection.ToLocalMeters(_originCoordinate, coordinate, out double east, out double north);
            marker.position = new Vector3((float)east, height, (float)north);
        }

        private static GameObject CreatePrimitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            renderer.material.color = color;
            return go;
        }

        private static Text CreateText(Transform parent, string name, Vector2 anchoredPosition, TextAnchor anchor, int fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor == TextAnchor.UpperCenter ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = rect.anchorMin;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(640f, 32f);

            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        private static void CreateButton(Transform parent, string name, string label, Vector2 anchoredPosition, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(140f, 40f);

            var image = go.AddComponent<Image>();
            image.color = new Color(0.18f, 0.42f, 0.78f, 1f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var text = CreateText(go.transform, "Label", Vector2.zero, TextAnchor.MiddleCenter, 18);
            var textRect = text.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            text.text = label;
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
