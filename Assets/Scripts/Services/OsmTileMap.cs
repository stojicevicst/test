using System.Collections;
using System.Collections.Generic;
using System.IO;
using GeoGame.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace GeoGame.Services
{
    public sealed class OsmTileMap : MonoBehaviour
    {
        private const string UserAgent = "GeoSpacialGame/0.4.3 (Unity geolocation prototype)";
        private const string TileMaterialResource = "MapTileUnlit";
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static readonly string[] UrlTemplates =
        {
            "https://tile.openstreetmap.org/{0}/{1}/{2}.png",
            "https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{0}/{2}/{1}"
        };

        [SerializeField] private int zoom = 17;
        [SerializeField] private int radius = 2;
        [SerializeField] private int maxConcurrentDownloads = 2;
        [SerializeField] private float retryBaseSeconds = 2f;
        [SerializeField] private float retryMaxSeconds = 30f;

        private readonly Dictionary<MapTileId, TileView> _tiles = new();
        private readonly Queue<MapTileId> _pending = new();
        private readonly HashSet<MapTileId> _queued = new();
        private GeoCoordinate _origin;
        private bool _hasOrigin;
        private MapTileId _centerTile;
        private int _inFlight;
        private Coroutine _pump;
        private Material _template;
        private int _loadedCount;
        private int _failedCount;

        public bool HasOrigin => _hasOrigin;
        public int LoadedTileCount => _loadedCount;
        public string StatusMessage { get; private set; } = "Map waiting for GPS";

        public void SetOrigin(GeoCoordinate origin)
        {
            _origin = origin;
            _hasOrigin = true;
            ClearTiles();
            StatusMessage = "Map origin locked. Loading streets...";
        }

        public void SetView(GeoCoordinate location)
        {
            if (!_hasOrigin)
                return;

            MapTileId center = WebMercator.ToTile(location, zoom);
            RefreshVisibleTiles(center);
        }

        private void Update()
        {
            RetryFailedTiles();
        }

        private void RefreshVisibleTiles(MapTileId center)
        {
            _centerTile = center;
            int n = WebMercator.TileCount(zoom);

            for (int dy = -radius; dy <= radius; dy++)
            {
                int y = center.Y + dy;
                if (y < 0 || y >= n)
                    continue;

                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = WebMercator.WrapIndex(center.X + dx, n);
                    EnsureTile(new MapTileId(zoom, x, y));
                }
            }

            UnloadFarTiles();
            StatusMessage = _loadedCount > 0
                ? $"Map {zoom}  tiles {_loadedCount}/{(radius * 2 + 1) * (radius * 2 + 1)}"
                : "Loading map tiles...";
        }

        private void EnsureTile(MapTileId id)
        {
            if (_tiles.ContainsKey(id) || _queued.Contains(id))
                return;

            _tiles[id] = CreatePlaceholder(id);
            _queued.Add(id);
            _pending.Enqueue(id);

            if (_pump == null)
                _pump = StartCoroutine(PumpDownloads());
        }

        private IEnumerator PumpDownloads()
        {
            while (_pending.Count > 0 || _inFlight > 0)
            {
                while (_inFlight < maxConcurrentDownloads && _pending.Count > 0)
                {
                    MapTileId id = _pending.Dequeue();
                    _queued.Remove(id);
                    StartCoroutine(LoadTile(id));
                }

                yield return null;
            }

            _pump = null;
        }

        private IEnumerator LoadTile(MapTileId id)
        {
            _inFlight++;

            string cachePath = CachePath(id);
            if (File.Exists(cachePath))
            {
                byte[] cached = File.ReadAllBytes(cachePath);
                if (ApplyTexture(id, cached))
                {
                    _inFlight--;
                    yield break;
                }
            }

            bool loaded = false;
            for (int i = 0; i < UrlTemplates.Length && !loaded; i++)
            {
                string url = string.Format(UrlTemplates[i], id.Zoom, id.X, id.Y);
                using UnityWebRequest request = UnityWebRequest.Get(url);
                request.timeout = 12;
                request.SetRequestHeader("User-Agent", UserAgent);
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success || request.downloadHandler.data == null)
                    continue;

                byte[] data = request.downloadHandler.data;
                if (data.Length < 2048)
                    continue;
                if (!ApplyTexture(id, data))
                    continue;

                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cachePath) ?? cachePath);
                    File.WriteAllBytes(cachePath, data);
                }
                catch
                {
                    // Cache is optional; the tile is already on screen.
                }

                loaded = true;
            }

            if (!loaded)
            {
                if (_tiles.TryGetValue(id, out TileView failedView))
                {
                    failedView.Failed = true;
                    failedView.RetryAttempt++;
                    float delay = Mathf.Min(retryMaxSeconds, retryBaseSeconds * Mathf.Pow(2f, failedView.RetryAttempt - 1));
                    failedView.NextRetryTime = Time.unscaledTime + delay;
                }

                _failedCount++;
                StatusMessage = $"Map tile failed ({_failedCount}). Retrying...";
            }

            _inFlight--;
        }

        private void RetryFailedTiles()
        {
            if (!_hasOrigin || _tiles.Count == 0)
                return;

            float now = Time.unscaledTime;
            foreach (KeyValuePair<MapTileId, TileView> pair in _tiles)
            {
                TileView view = pair.Value;
                if (!view.Failed || view.Texture != null)
                    continue;
                if (now < view.NextRetryTime)
                    continue;
                if (_queued.Contains(pair.Key))
                    continue;

                view.Failed = false;
                _queued.Add(pair.Key);
                _pending.Enqueue(pair.Key);
            }

            if (_pending.Count > 0 && _pump == null)
                _pump = StartCoroutine(PumpDownloads());
        }

        private bool ApplyTexture(MapTileId id, byte[] png)
        {
            if (!_tiles.TryGetValue(id, out TileView view) || view.Renderer == null)
                return false;

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            if (!texture.LoadImage(png, false))
            {
                Destroy(texture);
                return false;
            }

            if (view.Texture != null)
                Destroy(view.Texture);

            view.Texture = texture;
            view.Failed = false;
            view.RetryAttempt = 0;
            BindTileTexture(view.Renderer, texture);
            _loadedCount++;
            StatusMessage = $"Map {zoom}  tiles {_loadedCount}";
            return true;
        }

        private TileView CreatePlaceholder(MapTileId id)
        {
            GeoCoordinate nw = WebMercator.TileNorthWest(id);
            GeoCoordinate se = WebMercator.TileSouthEast(id);
            GeoProjection.ToLocalMeters(_origin, nw, out double eastNw, out double northNw);
            GeoProjection.ToLocalMeters(_origin, se, out double eastSe, out double northSe);

            float width = (float)(eastSe - eastNw);
            float depth = (float)(northNw - northSe);
            var center = new Vector3(
                (float)((eastNw + eastSe) * 0.5),
                -0.02f,
                (float)((northNw + northSe) * 0.5));

            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = $"Tile_{id}";
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            float sx = Mathf.Max(0.01f, width / 10f) * 1.002f;
            float sz = Mathf.Max(0.01f, depth / 10f) * 1.002f;
            go.transform.localScale = new Vector3(sx, 1f, sz);

            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.material = CreateTileMaterial();

            var collider = go.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            return new TileView { Object = go, Renderer = renderer };
        }

        private Material CreateTileMaterial()
        {
            if (_template == null)
                _template = Resources.Load<Material>(TileMaterialResource);

            Material material;
            if (_template != null)
            {
                material = new Material(_template);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                                Shader.Find("Unlit/Texture") ??
                                Shader.Find("Sprites/Default");
                material = new Material(shader);
            }

            material.enableInstancing = false;
            BindTileColor(material, new Color(0.18f, 0.2f, 0.22f, 1f));
            return material;
        }

        private static void BindTileTexture(Renderer renderer, Texture2D texture)
        {
            Material material = renderer.material;
            if (material.HasProperty(BaseMapId))
                material.SetTexture(BaseMapId, texture);
            if (material.HasProperty(MainTexId))
                material.SetTexture(MainTexId, texture);
            material.mainTexture = texture;
            BindTileColor(material, Color.white);

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetTexture(BaseMapId, texture);
            block.SetTexture(MainTexId, texture);
            block.SetColor(BaseColorId, Color.white);
            block.SetColor(ColorId, Color.white);
            renderer.SetPropertyBlock(block);
        }

        private static void BindTileColor(Material material, Color color)
        {
            if (material.HasProperty(BaseColorId))
                material.SetColor(BaseColorId, color);
            if (material.HasProperty(ColorId))
                material.SetColor(ColorId, color);
        }

        private void UnloadFarTiles()
        {
            var remove = new List<MapTileId>();
            foreach (KeyValuePair<MapTileId, TileView> pair in _tiles)
            {
                if (WebMercator.ChebyshevDistance(pair.Key, _centerTile) > radius)
                    remove.Add(pair.Key);
            }

            for (int i = 0; i < remove.Count; i++)
                DestroyTile(remove[i]);
        }

        private void DestroyTile(MapTileId id)
        {
            if (!_tiles.TryGetValue(id, out TileView view))
                return;

            if (view.Texture != null)
            {
                Destroy(view.Texture);
                _loadedCount = Mathf.Max(0, _loadedCount - 1);
            }
            if (view.Object != null)
                Destroy(view.Object);
            if (view.Renderer != null && view.Renderer.material != null)
                Destroy(view.Renderer.material);

            _tiles.Remove(id);
        }

        private void ClearTiles()
        {
            var ids = new List<MapTileId>(_tiles.Keys);
            for (int i = 0; i < ids.Count; i++)
                DestroyTile(ids[i]);

            _pending.Clear();
            _queued.Clear();
            _loadedCount = 0;
            _failedCount = 0;
        }

        private void OnDestroy()
        {
            ClearTiles();
        }

        private string CachePath(MapTileId id)
        {
            return Path.Combine(Application.persistentDataPath, "map-tiles-v2", $"{id.Zoom}_{id.X}_{id.Y}.png");
        }

        private sealed class TileView
        {
            public GameObject Object;
            public Renderer Renderer;
            public Texture2D Texture;
            public bool Failed;
            public int RetryAttempt;
            public float NextRetryTime;
        }
    }
}
