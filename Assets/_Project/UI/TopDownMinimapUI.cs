using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Minimapa cenital (vista desde arriba) en la esquina superior izquierda del HUD.
    /// Muestra la red vial de Neighborhood_01, la posición/orientación en vivo del jugador
    /// y resalta en VERDE brillante todas las calles (StreetZone) controladas por el jugador.
    /// </summary>
    public class TopDownMinimapUI : MonoBehaviour
    {
        public const string PlayerOwnerId = "Player";

        // Límites del mundo correspondientes a la red vial Opción A v2
        [SerializeField] private float worldMinX = -114f;
        [SerializeField] private float worldMaxX = 121f;
        [SerializeField] private float worldMinZ = -52f;
        [SerializeField] private float worldMaxZ = 180f;
        [SerializeField] private int textureSize = 256;

        [Header("UI References (auto-created if null)")]
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private RawImage mapImage;
        [SerializeField] private RectTransform playerMarker;
        [SerializeField] private Text statusText;

        private Texture2D _mapTexture;
        private Color32[] _basePixels;
        private Color32[] _workPixels;
        private StreetZone[] _zones;
        private Transform _playerTransform;
        private bool _dirty = true;
        private bool _subscribed;
        private float _pollTimer;

        public RectTransform PanelRoot => panelRoot;
        public RawImage MapImage => mapImage;
        public Text StatusText => statusText;

        public static Color32 ResolveStreetColor(string ownerId)
        {
            if (string.Equals(ownerId, PlayerOwnerId, StringComparison.OrdinalIgnoreCase))
            {
                return new Color32(34, 232, 98, 255); // Verde brillante: calle controlada por el jugador
            }
            if (!string.IsNullOrEmpty(ownerId) && !string.Equals(ownerId, "Neutral", StringComparison.OrdinalIgnoreCase))
            {
                return new Color32(230, 82, 74, 235); // Rojo suave: calle rival
            }
            return new Color32(150, 160, 175, 190); // Gris neutro: libre
        }

        public Vector2 WorldToNormalized(Vector3 worldPos)
        {
            float nx = Mathf.InverseLerp(worldMinX, worldMaxX, worldPos.x);
            float nz = Mathf.InverseLerp(worldMinZ, worldMaxZ, worldPos.z);
            return new Vector2(Mathf.Clamp01(nx), Mathf.Clamp01(nz));
        }

        private void Awake()
        {
            EnsureUiBuilt();
            EnsureTextureBuilt();
        }

        private void OnEnable()
        {
            SubscribeEvents();
            _dirty = true;
        }

        private void Start()
        {
            RefreshZonesCache();
            RedrawStreetOverlays();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            if (_mapTexture != null)
            {
                if (Application.isPlaying) Destroy(_mapTexture);
                else DestroyImmediate(_mapTexture);
            }
        }

        public void SetZonesForTest(StreetZone[] zones)
        {
            _zones = zones;
            EnsureUiBuilt();
            EnsureTextureBuilt();
            RedrawStreetOverlays();
        }

        private void Update()
        {
            UpdatePlayerMarker();

            _pollTimer += Time.deltaTime;
            if (_pollTimer >= 1.0f)
            {
                _pollTimer = 0f;
                if (_zones == null || _zones.Length == 0) RefreshZonesCache();
                _dirty = true;
            }

            if (_dirty)
            {
                _dirty = false;
                RedrawStreetOverlays();
            }
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<StreetZoneOwnerChangedEvent>(OnTerritoryChanged);
            EventBus.Subscribe<ZonePurchasedEvent>(OnZonePurchased);
            EventBus.Subscribe<TerritoryInvasionResolvedEvent>(OnInvasionResolved);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<StreetZoneOwnerChangedEvent>(OnTerritoryChanged);
            EventBus.Unsubscribe<ZonePurchasedEvent>(OnZonePurchased);
            EventBus.Unsubscribe<TerritoryInvasionResolvedEvent>(OnInvasionResolved);
        }

        private void OnTerritoryChanged(StreetZoneOwnerChangedEvent _) => _dirty = true;
        private void OnZonePurchased(ZonePurchasedEvent _) => _dirty = true;
        private void OnInvasionResolved(TerritoryInvasionResolvedEvent _) => _dirty = true;

        private void RefreshZonesCache()
        {
            _zones = FindObjectsByType<StreetZone>();
        }

        private void UpdatePlayerMarker()
        {
            if (playerMarker == null || mapImage == null) return;
            if (_playerTransform == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) _playerTransform = p.transform;
            }
            if (_playerTransform == null) return;

            Vector2 norm = WorldToNormalized(_playerTransform.position);
            Rect rect = mapImage.rectTransform.rect;
            float x = (norm.x - 0.5f) * rect.width;
            float y = (norm.y - 0.5f) * rect.height;
            playerMarker.anchoredPosition = new Vector2(x, y);
            playerMarker.localRotation = Quaternion.Euler(0f, 0f, -_playerTransform.eulerAngles.y);
        }

        public void RedrawStreetOverlays()
        {
            if (_mapTexture == null || _basePixels == null || _workPixels == null) return;

            Array.Copy(_basePixels, _workPixels, _basePixels.Length);

            int ownedCount = 0;
            int totalCount = 0;

            if (_zones != null)
            {
                for (int i = 0; i < _zones.Length; i++)
                {
                    var z = _zones[i];
                    if (z == null) continue;
                    totalCount++;

                    bool isPlayer = string.Equals(z.OwnerId, PlayerOwnerId, StringComparison.OrdinalIgnoreCase);
                    if (isPlayer) ownedCount++;

                    Color32 col = ResolveStreetColor(z.OwnerId);
                    Vector3 p0 = z.CurbMetersToWorld(0f, z.LaneOffsetX * 0.5f);
                    Vector3 p1 = z.CurbMetersToWorld(z.CurbLengthMeters, z.LaneOffsetX * 0.5f);

                    // Borde oscuro sutil + línea gruesa de calle controlada
                    DrawWorldSegment(_workPixels, p0, p1, isPlayer ? 5 : 3, isPlayer ? new Color32(10, 75, 30, 255) : new Color32(30, 30, 35, 220));
                    DrawWorldSegment(_workPixels, p0, p1, isPlayer ? 3 : 2, col);
                }
            }

            _mapTexture.SetPixels32(_workPixels);
            _mapTexture.Apply(false);

            if (statusText != null)
            {
                statusText.text = $"TUS CALLES: {ownedCount}/{totalCount}";
            }
        }

        private void EnsureUiBuilt()
        {
            if (panelRoot != null && mapImage != null && playerMarker != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            panelRoot = rt;

            // Esquina superior izquierda fija (208x228 con borde croto)
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(16f, -16f);
            rt.sizeDelta = new Vector2(204f, 226f);

            var bg = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            bg.color = new Color(0.11f, 0.12f, 0.15f, 0.92f);
            bg.raycastTarget = false;

            var outline = GetComponent<Outline>() ?? gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.68f, 0.55f, 0.36f, 0.95f); // Borde cartón/cinta croto
            outline.effectDistance = new Vector2(2f, -2f);

            // RawImage del mapa cenital (192x192)
            var mapGo = new GameObject("MapImage", typeof(RectTransform), typeof(RawImage));
            mapGo.transform.SetParent(transform, false);
            var mapRt = mapGo.GetComponent<RectTransform>();
            mapRt.anchorMin = new Vector2(0.5f, 1f);
            mapRt.anchorMax = new Vector2(0.5f, 1f);
            mapRt.pivot = new Vector2(0.5f, 1f);
            mapRt.anchoredPosition = new Vector2(0f, -6f);
            mapRt.sizeDelta = new Vector2(192f, 192f);
            mapImage = mapGo.GetComponent<RawImage>();
            mapImage.raycastTarget = false;

            // Indicador de Norte ("N")
            var northGo = new GameObject("NorthBadge", typeof(RectTransform), typeof(Text));
            northGo.transform.SetParent(mapGo.transform, false);
            var nRt = northGo.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 1f);
            nRt.anchorMax = new Vector2(0.5f, 1f);
            nRt.pivot = new Vector2(0.5f, 1f);
            nRt.anchoredPosition = new Vector2(0f, -2f);
            nRt.sizeDelta = new Vector2(24f, 16f);
            var nText = northGo.GetComponent<Text>();
            nText.text = "N";
            nText.alignment = TextAnchor.MiddleCenter;
            nText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nText.fontSize = 11;
            nText.fontStyle = FontStyle.Bold;
            nText.color = new Color(0.98f, 0.85f, 0.32f, 0.95f);
            nText.raycastTarget = false;

            // Marcador del jugador (punto blanco + flecha de dirección)
            var markerGo = new GameObject("PlayerMarker", typeof(RectTransform), typeof(Image));
            markerGo.transform.SetParent(mapGo.transform, false);
            playerMarker = markerGo.GetComponent<RectTransform>();
            playerMarker.anchorMin = new Vector2(0.5f, 0.5f);
            playerMarker.anchorMax = new Vector2(0.5f, 0.5f);
            playerMarker.pivot = new Vector2(0.5f, 0.5f);
            playerMarker.sizeDelta = new Vector2(9f, 9f);
            var markerImg = markerGo.GetComponent<Image>();
            markerImg.color = new Color(1f, 0.96f, 0.25f, 1f);
            markerImg.raycastTarget = false;

            var noseGo = new GameObject("DirectionTip", typeof(RectTransform), typeof(Image));
            noseGo.transform.SetParent(markerGo.transform, false);
            var noseRt = noseGo.GetComponent<RectTransform>();
            noseRt.anchorMin = new Vector2(0.5f, 1f);
            noseRt.anchorMax = new Vector2(0.5f, 1f);
            noseRt.pivot = new Vector2(0.5f, 0f);
            noseRt.anchoredPosition = new Vector2(0f, 0f);
            noseRt.sizeDelta = new Vector2(3f, 6f);
            var noseImg = noseGo.GetComponent<Image>();
            noseImg.color = Color.white;
            noseImg.raycastTarget = false;

            // Pie compacto con contador de calles en verde
            var footerGo = new GameObject("FooterText", typeof(RectTransform), typeof(Text));
            footerGo.transform.SetParent(transform, false);
            var fRt = footerGo.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0f, 3f);
            fRt.sizeDelta = new Vector2(-12f, 20f);
            statusText = footerGo.GetComponent<Text>();
            statusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            statusText.fontSize = 11;
            statusText.fontStyle = FontStyle.Bold;
            statusText.alignment = TextAnchor.MiddleCenter;
            statusText.color = new Color(0.28f, 0.92f, 0.48f, 1f);
            statusText.text = "TUS CALLES: 0/0";
            statusText.raycastTarget = false;
        }

        private void EnsureTextureBuilt()
        {
            if (_mapTexture != null) return;

            int s = Mathf.Clamp(textureSize, 128, 512);
            _mapTexture = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _basePixels = new Color32[s * s];
            _workPixels = new Color32[s * s];

            BakeStaticCityBase(_basePixels, s);
            Array.Copy(_basePixels, _workPixels, _basePixels.Length);
            _mapTexture.SetPixels32(_workPixels);
            _mapTexture.Apply(false);

            if (mapImage != null)
            {
                mapImage.texture = _mapTexture;
            }
        }

        private void BakeStaticCityBase(Color32[] pixels, int s)
        {
            Color32 colOuter = new Color32(36, 54, 40, 255);
            Color32 colUrbano = new Color32(58, 72, 92, 255);
            Color32 colRicos = new Color32(44, 78, 64, 255);
            Color32 colPeligroso = new Color32(84, 56, 58, 255);
            Color32 colEstadio = new Color32(84, 70, 44, 255);
            Color32 colAsphalt = new Color32(34, 38, 46, 255);
            Color32 colYellow = new Color32(230, 192, 56, 255);
            Color32 colGrass = new Color32(48, 114, 62, 255);
            Color32 colStadiumWall = new Color32(148, 122, 66, 255);
            Color32 colVip = new Color32(32, 130, 86, 255);

            for (int i = 0; i < pixels.Length; i++) pixels[i] = colOuter;

            // Cuadrantes de barrios dentro del anillo (x=-101.5..108.5, z=-40..168)
            FillWorldRect(pixels, -96f, -3f, 70f, 162f, colUrbano);     // NO: Urbano
            FillWorldRect(pixels, 10f, 103f, 70f, 162f, colRicos);      // NE: Ricos
            FillWorldRect(pixels, -96f, -3f, -34f, 58f, colPeligroso);  // SO: Peligroso
            FillWorldRect(pixels, 10f, 103f, -34f, 58f, colEstadio);    // SE: Estadio

            // Calles internas locales
            FillWorldRect(pixels, -36.8f, -28.2f, 64f, 168f, colAsphalt); // Urbano NS1
            FillWorldRect(pixels, -70.8f, -62.2f, 64f, 168f, colAsphalt); // Urbano NS2
            FillWorldRect(pixels, -101f, 3.5f, 111.7f, 120.3f, colAsphalt); // Urbano EW
            FillWorldRect(pixels, 37.2f, 45.8f, 64f, 168f, colAsphalt);   // Ricos NS1
            FillWorldRect(pixels, 73.2f, 81.8f, 64f, 168f, colAsphalt);   // Ricos NS2
            FillWorldRect(pixels, 3.5f, 108f, 111.7f, 120.3f, colAsphalt); // Ricos EW
            FillWorldRect(pixels, -42.8f, -34.2f, -40f, 64f, colAsphalt); // Peligroso NS1
            FillWorldRect(pixels, -74.8f, -66.2f, 12f, 64f, colAsphalt);  // Peligroso NS2 N
            FillWorldRect(pixels, -62.8f, -54.2f, -40f, 12f, colAsphalt); // Peligroso NS2 S
            FillWorldRect(pixels, -101f, -15f, 7.7f, 16.3f, colAsphalt);  // Peligroso EW

            // Dársena VIP (Ricos) + Plaza Barrial (Urbano)
            FillWorldRect(pixels, 46.5f, 72.5f, 138f, 154f, colAsphalt);
            FillWorldRect(pixels, 46.5f, 72.5f, 137f, 139f, colVip);
            FillWorldRect(pixels, -92f, -81f, 78f, 108f, colGrass);

            // Playa de Parking + Estadio con cancha verde (SE)
            FillWorldRect(pixels, 20.5f, 62.5f, -20f, 44f, colAsphalt);
            FillWorldRect(pixels, 37.2f, 45.8f, -40f, 64f, colAsphalt);
            FillWorldRect(pixels, 69.5f, 98.5f, -19f, 41f, colStadiumWall);
            FillWorldRect(pixels, 75.5f, 92.5f, -13f, 35f, colGrass);

            // Anillo Perimetral 2 carriles
            FillWorldRect(pixels, -107f, 114f, 162.5f, 173.5f, colAsphalt);
            FillWorldRect(pixels, -107f, 114f, -45.5f, -34.5f, colAsphalt);
            FillWorldRect(pixels, -107f, -96f, -45.5f, 173.5f, colAsphalt);
            FillWorldRect(pixels, 103f, 114f, -45.5f, 173.5f, colAsphalt);

            // Cruz de Avenidas principales 2 carriles
            FillWorldRect(pixels, -107f, 114f, 58f, 70f, colAsphalt);
            FillWorldRect(pixels, -2.5f, 9.5f, -45.5f, 173.5f, colAsphalt);

            // Líneas amarillas centrales
            FillWorldRect(pixels, -96f, -16f, 63.4f, 64.6f, colYellow);
            FillWorldRect(pixels, 23f, 103f, 63.4f, 64.6f, colYellow);
            FillWorldRect(pixels, 2.9f, 4.1f, -34f, 44f, colYellow);
            FillWorldRect(pixels, 2.9f, 4.1f, 84f, 162f, colYellow);

            // Rotonda Central + Plaza Verde
            FillWorldCircle(pixels, 3.5f, 64f, 18.5f, colAsphalt);
            FillWorldCircle(pixels, 3.5f, 64f, 9.5f, colYellow);
            FillWorldCircle(pixels, 3.5f, 64f, 8.2f, colGrass);
        }

        private void FillWorldRect(Color32[] pixels, float minX, float maxX, float minZ, float maxZ, Color32 color)
        {
            int s = _mapTexture.width;
            Vector2 p0 = WorldToNormalized(new Vector3(minX, 0f, minZ));
            Vector2 p1 = WorldToNormalized(new Vector3(maxX, 0f, maxZ));
            int x0 = Mathf.Clamp(Mathf.FloorToInt(p0.x * s), 0, s - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(p1.x * s), 0, s - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(p0.y * s), 0, s - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(p1.y * s), 0, s - 1);

            for (int y = y0; y <= y1; y++)
            {
                int row = y * s;
                for (int x = x0; x <= x1; x++)
                {
                    pixels[row + x] = color;
                }
            }
        }

        private void FillWorldCircle(Color32[] pixels, float cx, float cz, float radiusMeters, Color32 color)
        {
            int s = _mapTexture.width;
            Vector2 c = WorldToNormalized(new Vector3(cx, 0f, cz));
            float rx = radiusMeters / (worldMaxX - worldMinX) * s;
            float ry = radiusMeters / (worldMaxZ - worldMinZ) * s;
            int px = Mathf.RoundToInt(c.x * s);
            int py = Mathf.RoundToInt(c.y * s);
            int irx = Mathf.CeilToInt(rx);
            int iry = Mathf.CeilToInt(ry);

            for (int dy = -iry; dy <= iry; dy++)
            {
                int y = py + dy;
                if (y < 0 || y >= s) continue;
                int row = y * s;
                for (int dx = -irx; dx <= irx; dx++)
                {
                    int x = px + dx;
                    if (x < 0 || x >= s) continue;
                    float nx = dx / rx;
                    float ny = dy / ry;
                    if (nx * nx + ny * ny <= 1f) pixels[row + x] = color;
                }
            }
        }

        private void DrawWorldSegment(Color32[] pixels, Vector3 a, Vector3 b, int radiusPx, Color32 color)
        {
            int s = _mapTexture.width;
            Vector2 na = WorldToNormalized(a) * (s - 1);
            Vector2 nb = WorldToNormalized(b) * (s - 1);
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(na, nb) * 1.5f));

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int cx = Mathf.RoundToInt(Mathf.Lerp(na.x, nb.x, t));
                int cy = Mathf.RoundToInt(Mathf.Lerp(na.y, nb.y, t));
                for (int dy = -radiusPx; dy <= radiusPx; dy++)
                {
                    int y = cy + dy;
                    if (y < 0 || y >= s) continue;
                    int row = y * s;
                    for (int dx = -radiusPx; dx <= radiusPx; dx++)
                    {
                        int x = cx + dx;
                        if (x < 0 || x >= s) continue;
                        if (dx * dx + dy * dy <= radiusPx * radiusPx)
                        {
                            pixels[row + x] = color;
                        }
                    }
                }
            }
        }
    }
}
