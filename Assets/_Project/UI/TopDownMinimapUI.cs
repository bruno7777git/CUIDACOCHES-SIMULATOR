using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Minimapa cenital (vista desde arriba) en la esquina superior izquierda del HUD.
    /// Muestra la red vial paramétrica derivada de CityLayoutSpec, la posición/orientación
    /// en vivo del jugador y resalta en VERDE brillante todas las calles (StreetZone) controladas.
    /// </summary>
    public class TopDownMinimapUI : MonoBehaviour
    {
        public const string PlayerOwnerId = "Player";

        // Límites del mundo sincronizados con CityLayoutSpec
        [SerializeField] private float worldMinX = CityLayoutSpec.WorldMinX;
        [SerializeField] private float worldMaxX = CityLayoutSpec.WorldMaxX;
        [SerializeField] private float worldMinZ = CityLayoutSpec.WorldMinZ;
        [SerializeField] private float worldMaxZ = CityLayoutSpec.WorldMaxZ;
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
        private int _ownedCount;
        private int _totalCount;
        private LocaleService _boundLocale;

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
            ApplyLayoutBounds();
            EnsureUiBuilt();
            EnsureTextureBuilt();
        }

        private void ApplyLayoutBounds()
        {
            worldMinX = CityLayoutSpec.WorldMinX;
            worldMaxX = CityLayoutSpec.WorldMaxX;
            worldMinZ = CityLayoutSpec.WorldMinZ;
            worldMaxZ = CityLayoutSpec.WorldMaxZ;
        }

        private void OnEnable()
        {
            SubscribeEvents();
            BindLocale();
            _dirty = true;
        }

        private void BindLocale()
        {
            var target = CoreServices.LocaleService;
            if (ReferenceEquals(_boundLocale, target)) return;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = target;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshStatusText();
        }

        private void Start()
        {
            BindLocale();
            RefreshZonesCache();
            RedrawStreetOverlays();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            if (_boundLocale != null)
            {
                _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
                _boundLocale = null;
            }
        }

        private void OnDestroy()
        {
            if (_boundLocale != null)
            {
                _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
                _boundLocale = null;
            }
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
                if (_zones == null || _zones.Length == 0)
                {
                    RefreshZonesCache();
                    if (_zones != null && _zones.Length > 0) _dirty = true;
                }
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
            BindLocale();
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

            _ownedCount = ownedCount;
            _totalCount = totalCount;
            RefreshStatusText();
        }

        private void RefreshStatusText()
        {
            if (statusText == null) return;
            string pattern = Loc("minimap_streets", "TUS CALLES: {0}/{1}");
            try
            {
                statusText.text = string.Format(pattern, _ownedCount, _totalCount);
            }
            catch
            {
                statusText.text = pattern;
            }
        }

        private static string Loc(string key, string fallback)
        {
            var locale = CoreServices.LocaleService;
            if (locale == null) return fallback;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? fallback : value;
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
            statusText.text = Loc("minimap_streets", "TUS CALLES: {0}/{1}").Replace("{0}", "0").Replace("{1}", "0");
            statusText.raycastTarget = false;
        }

        private void EnsureTextureBuilt()
        {
            ApplyLayoutBounds();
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

            // Cuadrantes de barrios desde CityLayoutSpec
            var districts = CityLayoutSpec.GetAllDistricts();
            for (int i = 0; i < districts.Count; i++)
            {
                var d = districts[i];
                Color32 col = colUrbano;
                if (d.NeighborhoodId == "ricos") col = colRicos;
                else if (d.NeighborhoodId == "peligroso") col = colPeligroso;
                else if (d.NeighborhoodId == "estadio") col = colEstadio;
                FillWorldRect(pixels, d.BoundsXZ.xMin, d.BoundsXZ.xMax, d.BoundsXZ.yMin, d.BoundsXZ.yMax, col);
            }

            // Todas las vías (avenidas, anillo, calles internas, accesos, playa y dársena VIP)
            var roads = CityLayoutSpec.GetAllRoads();
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i];
                FillWorldRect(pixels, r.MinX, r.MaxX, r.MinZ, r.MaxZ, colAsphalt);
            }

            // Manzanas (para dibujar veredas/lotes con nitidez sobre el asfalto si corresponde)
            var blocks = CityLayoutSpec.GetAllBlocks();
            for (int i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                Color32 col = colUrbano;
                if (b.NeighborhoodId == "ricos") col = colRicos;
                else if (b.NeighborhoodId == "peligroso") col = colPeligroso;
                else if (b.NeighborhoodId == "estadio") col = colEstadio;
                FillWorldRect(pixels, b.MinX, b.MaxX, b.MinZ, b.MaxZ, col);
            }

            // Dársena VIP (Ricos) + borde verde
            var vip = CityLayoutSpec.VipBayRect;
            FillWorldRect(pixels, vip.xMin, vip.xMax, vip.yMin, vip.yMax, colAsphalt);
            FillWorldRect(pixels, vip.xMin, vip.xMax, vip.yMin - 1.0f, vip.yMin + 0.6f, colVip);

            // Plaza Barrial (Urbano U_SW)
            var plaza = CityLayoutSpec.PlazaUrbanoRect;
            FillWorldRect(pixels, plaza.xMin, plaza.xMax, plaza.yMin, plaza.yMax, colGrass);

            // Complejo Estadio + Cancha verde (SE)
            var stad = CityLayoutSpec.StadiumComplexRect;
            FillWorldRect(pixels, stad.xMin + 4f, stad.xMax - 2f, stad.yMin + 12f, stad.yMax - 12f, colStadiumWall);
            var pitch = CityLayoutSpec.StadiumPitchRect;
            FillWorldRect(pixels, pitch.xMin, pitch.xMax, pitch.yMin, pitch.yMax, colGrass);

            // Doble línea amarilla central en la cruz de avenidas
            float ro = CityLayoutSpec.RoundaboutOuterRadius + 1.5f;
            float ix = CityLayoutSpec.InnerBoundX;
            float iz = CityLayoutSpec.InnerBoundZ;
            FillWorldRect(pixels, -ix, -ro, -0.5f, 0.5f, colYellow);
            FillWorldRect(pixels, ro, ix, -0.5f, 0.5f, colYellow);
            FillWorldRect(pixels, -0.5f, 0.5f, -iz, -ro, colYellow);
            FillWorldRect(pixels, -0.5f, 0.5f, ro, iz, colYellow);

            // Rotonda Central + Cordón Amarillo + Plaza Verde
            FillWorldCircle(pixels, CityLayoutSpec.Center.x, CityLayoutSpec.Center.y, CityLayoutSpec.RoundaboutOuterRadius, colAsphalt);
            FillWorldCircle(pixels, CityLayoutSpec.Center.x, CityLayoutSpec.Center.y, CityLayoutSpec.RoundaboutCurbOuterRadius, colYellow);
            FillWorldCircle(pixels, CityLayoutSpec.Center.x, CityLayoutSpec.Center.y, CityLayoutSpec.RoundaboutInnerRadius, colGrass);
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
