using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Genera y cachea sprites procedurales para la identidad visual "Croto / Villero Estilizado":
    /// 9-slice redondeados, círculos, wallpaper nocturno, vidrio roto en esquina, cinta aisladora/duct-tape,
    /// cartón corrugado mojado, pizarra de almacén, fieltro gastado, marcos de slots/barras e íconos 32×32.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ProceduralUiSprites
    {
        private static readonly Dictionary<int, Sprite> RoundedCache = new Dictionary<int, Sprite>();
        private static readonly Dictionary<string, Sprite> ItemIconCache = new Dictionary<string, Sprite>();
        private static Sprite _circleSprite;
        private static Sprite _wallpaperSprite;
        private static Sprite _screenCrackSprite;
        private static Sprite _ductTapeSprite;
        private static Sprite _wetCardboardSprite;
        private static Sprite _chalkboardSprite;
        private static Sprite _wornFeltSprite;
        private static Sprite _slotFrameSprite;
        private static Sprite _barFrameSprite;
        private static Sprite _barFillSprite;
        private static Sprite _heartIcon;
        private static Sprite _boltIcon;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            foreach (var kv in RoundedCache) DestroySprite(kv.Value);
            RoundedCache.Clear();
            foreach (var kv in ItemIconCache) DestroySprite(kv.Value);
            ItemIconCache.Clear();
            DestroySprite(_circleSprite); _circleSprite = null;
            DestroySprite(_wallpaperSprite); _wallpaperSprite = null;
            DestroySprite(_screenCrackSprite); _screenCrackSprite = null;
            DestroySprite(_ductTapeSprite); _ductTapeSprite = null;
            DestroySprite(_wetCardboardSprite); _wetCardboardSprite = null;
            DestroySprite(_chalkboardSprite); _chalkboardSprite = null;
            DestroySprite(_wornFeltSprite); _wornFeltSprite = null;
            DestroySprite(_slotFrameSprite); _slotFrameSprite = null;
            DestroySprite(_barFrameSprite); _barFrameSprite = null;
            DestroySprite(_barFillSprite); _barFillSprite = null;
            DestroySprite(_heartIcon); _heartIcon = null;
            DestroySprite(_boltIcon); _boltIcon = null;
        }

        private static void DestroySprite(Sprite s)
        {
            if (s == null) return;
            var tex = s.texture;
            if (Application.isPlaying)
            {
                Object.Destroy(s);
                if (tex != null) Object.Destroy(tex);
            }
            else
            {
                Object.DestroyImmediate(s);
                if (tex != null) Object.DestroyImmediate(tex);
            }
        }

        public static Sprite GetRoundedRect(int radiusPx)
        {
            int r = Mathf.Clamp(radiusPx, 4, 48);
            if (RoundedCache.TryGetValue(r, out var cached) && cached != null) return cached;

            int size = Mathf.Max(64, r * 2 + 16);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = $"UI_RoundedRect_{r}"
            };

            var pixels = new Color32[size * size];
            float fr = r;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = 0f;
                    float dy = 0f;
                    if (x < fr) dx = fr - x;
                    else if (x > size - 1 - fr) dx = x - (size - 1 - fr);

                    if (y < fr) dy = fr - y;
                    else if (y > size - 1 - fr) dy = y - (size - 1 - fr);

                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(fr - dist + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var border = new Vector4(r, r, r, r);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = tex.name;
            RoundedCache[r] = sprite;
            return sprite;
        }

        public static Sprite GetCircle()
        {
            if (_circleSprite != null) return _circleSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_Circle"
            };
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float radius = center - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _circleSprite.name = tex.name;
            return _circleSprite;
        }

        public static Sprite GetPhoneWallpaper()
        {
            if (_wallpaperSprite != null) return _wallpaperSprite;
            const int w = 64;
            const int h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_PhoneWallpaper"
            };
            var pixels = new Color32[w * h];
            Color bottom = new Color(0.06f, 0.08f, 0.13f, 1f);
            Color mid = new Color(0.11f, 0.15f, 0.24f, 1f);
            Color top = new Color(0.18f, 0.12f, 0.23f, 1f);
            Color glow = new Color(0.95f, 0.62f, 0.16f, 0.20f);

            for (int y = 0; y < h; y++)
            {
                float ty = y / (float)(h - 1);
                Color baseCol = ty < 0.5f
                    ? Color.Lerp(bottom, mid, ty * 2f)
                    : Color.Lerp(mid, top, (ty - 0.5f) * 2f);
                for (int x = 0; x < w; x++)
                {
                    float tx = x / (float)(w - 1);
                    float dx = tx - 0.78f;
                    float dy = ty - 0.80f;
                    float radial = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 1.45f);
                    Color finalCol = Color.Lerp(baseCol, new Color(glow.r, glow.g, glow.b, 1f), radial * glow.a);
                    pixels[y * w + x] = finalCol;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _wallpaperSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _wallpaperSprite.name = tex.name;
            return _wallpaperSprite;
        }

        /// <summary>
        /// Grietas de vidrio roto irradiando desde la esquina superior derecha (impacto de golpe).
        /// Sutil y transparente para dar look croto sin obstruir la lectura.
        /// </summary>
        public static Sprite GetScreenCrackOverlay()
        {
            if (_screenCrackSprite != null) return _screenCrackSprite;
            const int size = 192;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_ScreenCrackCorner"
            };
            var pixels = new Color32[size * size];

            // Impact point near top-right corner
            Vector2 origin = new Vector2(size - 14f, size - 14f);

            // Radial fracture rays pointing down-left into screen
            Vector2[] rays =
            {
                new Vector2(-1.00f, -0.18f).normalized,
                new Vector2(-0.92f, -0.45f).normalized,
                new Vector2(-0.74f, -0.68f).normalized,
                new Vector2(-0.46f, -0.89f).normalized,
                new Vector2(-0.18f, -0.98f).normalized,
                new Vector2(-0.62f, -0.30f).normalized,
                new Vector2(-0.34f, -0.64f).normalized
            };
            float[] lengths = { 135f, 168f, 155f, 142f, 118f, 88f, 92f };

            for (int r = 0; r < rays.Length; r++)
            {
                Vector2 dir = rays[r];
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float len = lengths[r];
                for (float d = 0f; d < len; d += 0.6f)
                {
                    float jitter = Mathf.Sin(d * 0.14f + r * 2.1f) * 2.8f;
                    Vector2 p = origin + dir * d + perp * jitter;
                    float fade = Mathf.Clamp01(1f - (d / len)) * 0.85f;
                    PlotCrackPixel(pixels, size, p.x, p.y, fade);
                    PlotCrackPixel(pixels, size, p.x + 1f, p.y - 1f, fade * 0.35f);
                }
            }

            // Concentric spiderweb arcs near impact
            float[] ringRadii = { 16f, 34f, 56f, 82f };
            for (int k = 0; k < ringRadii.Length; k++)
            {
                float rad = ringRadii[k];
                float fade = Mathf.Lerp(0.75f, 0.30f, k / (float)ringRadii.Length);
                for (float a = 188f; a <= 264f; a += 1.2f)
                {
                    float radAngle = a * Mathf.Deg2Rad;
                    float wobble = Mathf.Sin(a * 0.25f + k * 1.7f) * 2.2f;
                    Vector2 p = origin + new Vector2(Mathf.Cos(radAngle), Mathf.Sin(radAngle)) * (rad + wobble);
                    PlotCrackPixel(pixels, size, p.x, p.y, fade);
                }
            }

            // Small frosted impact chip right at origin
            for (int y = size - 28; y < size; y++)
            {
                for (int x = size - 28; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), origin);
                    if (dist < 11f)
                    {
                        float a = Mathf.Clamp01(1f - dist / 11f) * 0.55f;
                        PlotCrackPixel(pixels, size, x, y, a);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _screenCrackSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _screenCrackSprite.name = tex.name;
            return _screenCrackSprite;
        }

        private static void PlotCrackPixel(Color32[] pixels, int size, float fx, float fy, float alpha01)
        {
            int ix = Mathf.RoundToInt(fx);
            int iy = Mathf.RoundToInt(fy);
            if (ix < 0 || ix >= size || iy < 0 || iy >= size) return;
            int idx = iy * size + ix;
            byte newA = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha01 * 255f), 0, 255);
            if (newA > pixels[idx].a)
            {
                pixels[idx] = new Color32(228, 242, 255, newA);
            }
        }

        /// <summary>Tira de cinta aisladora / duct-tape con bordes dentados y brillo sutil.</summary>
        public static Sprite GetDuctTapeSprite()
        {
            if (_ductTapeSprite != null) return _ductTapeSprite;
            const int w = 128;
            const int h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_DuctTape"
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float rib = Mathf.Sin(ny * Mathf.PI * 10f) * 0.04f;
                float sheen = Mathf.Exp(-Mathf.Pow((ny - 0.35f) * 4.5f, 2f)) * 0.14f;
                int jaggedL = (int)(Mathf.Abs(Mathf.Sin(y * 1.15f)) * 6f);
                int jaggedR = (int)(Mathf.Abs(Mathf.Cos(y * 1.35f)) * 6f);

                for (int x = 0; x < w; x++)
                {
                    if (x < jaggedL || x >= w - jaggedR)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float v = Mathf.Clamp01(0.78f + rib + sheen);
                    byte c = (byte)Mathf.RoundToInt(v * 255f);
                    pixels[y * w + x] = new Color32(c, c, c, 238);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _ductTapeSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _ductTapeSprite.name = tex.name;
            return _ductTapeSprite;
        }

        /// <summary>Cartón corrugado con bordes redondeados suaves, vetas y manchas de humedad.</summary>
        public static Sprite GetWetCardboardSprite()
        {
            if (_wetCardboardSprite != null) return _wetCardboardSprite;
            const int size = 96;
            const int r = 12;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_WetCardboard"
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x < r ? r - x : (x > size - 1 - r ? x - (size - 1 - r) : 0f);
                    float dy = y < r ? r - y : (y > size - 1 - r ? y - (size - 1 - r) : 0f);
                    float alpha = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);

                    // Corrugated ribs + damp corner stain
                    float rib = Mathf.Sin(x * 0.55f) * 0.045f + Mathf.Sin((x + y) * 0.22f) * 0.025f;
                    float wetDist = Vector2.Distance(new Vector2(x, y), new Vector2(size * 0.82f, size * 0.22f));
                    float wetStain = Mathf.Clamp01(1f - wetDist / 38f) * 0.24f;
                    float edgeDark = (x < 5 || x > size - 6 || y < 5 || y > size - 6) ? 0.12f : 0f;

                    float shade = Mathf.Clamp01(0.92f + rib - wetStain - edgeDark);
                    byte cr = (byte)Mathf.RoundToInt(shade * 255f);
                    byte cg = (byte)Mathf.RoundToInt(shade * 0.94f * 255f);
                    byte cb = (byte)Mathf.RoundToInt(shade * 0.84f * 255f);
                    pixels[y * size + x] = new Color32(cr, cg, cb, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var border = new Vector4(r, r, r, r);
            _wetCardboardSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _wetCardboardSprite.name = tex.name;
            return _wetCardboardSprite;
        }

        /// <summary>Pizarra oscura polvorienta de almacén de barrio con esquinas redondeadas.</summary>
        public static Sprite GetChalkboardSprite()
        {
            if (_chalkboardSprite != null) return _chalkboardSprite;
            const int size = 96;
            const int r = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_Chalkboard"
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x < r ? r - x : (x > size - 1 - r ? x - (size - 1 - r) : 0f);
                    float dy = y < r ? r - y : (y > size - 1 - r ? y - (size - 1 - r) : 0f);
                    float alpha = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);

                    float dust = Mathf.Abs(Mathf.Sin(x * 0.13f + y * 0.09f) * Mathf.Cos(y * 0.17f - x * 0.07f)) * 0.08f;
                    float vignette = Vector2.Distance(new Vector2(x, y), new Vector2(size * 0.5f, size * 0.5f)) / (size * 0.75f);
                    float shade = Mathf.Clamp01(0.92f + dust - vignette * 0.16f);
                    byte c = (byte)Mathf.RoundToInt(shade * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var border = new Vector4(r, r, r, r);
            _chalkboardSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _chalkboardSprite.name = tex.name;
            return _chalkboardSprite;
        }

        /// <summary>Fieltro verde gastado con viñeta oscura para mesas del Garito.</summary>
        public static Sprite GetWornFeltSprite()
        {
            if (_wornFeltSprite != null) return _wornFeltSprite;
            const int size = 96;
            const int r = 18;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_WornFelt"
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x < r ? r - x : (x > size - 1 - r ? x - (size - 1 - r) : 0f);
                    float dy = y < r ? r - y : (y > size - 1 - r ? y - (size - 1 - r) : 0f);
                    float alpha = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);

                    float grain = Mathf.Sin(x * 0.9f) * Mathf.Cos(y * 0.9f) * 0.035f;
                    float vignette = Vector2.Distance(new Vector2(x, y), new Vector2(size * 0.5f, size * 0.5f)) / (size * 0.70f);
                    float shade = Mathf.Clamp01(0.95f + grain - vignette * 0.25f);
                    byte c = (byte)Mathf.RoundToInt(shade * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var border = new Vector4(r, r, r, r);
            _wornFeltSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _wornFeltSprite.name = tex.name;
            return _wornFeltSprite;
        }

        /// <summary>
        /// Cuadrado redondeado 9-slice con bisel interior sutil para slots de inventario y hotbar.
        /// Base blanca neutra para teñir con el color de estado (normal / seleccionado / robado).
        /// </summary>
        public static Sprite GetSlotFrameSprite()
        {
            if (_slotFrameSprite != null) return _slotFrameSprite;
            const int size = 64;
            const int r = 12;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_SlotFrame"
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x < r ? r - x : (x > size - 1 - r ? x - (size - 1 - r) : 0f);
                    float dy = y < r ? r - y : (y > size - 1 - r ? y - (size - 1 - r) : 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(r - dist + 0.5f);

                    float edgeDist = r - dist;
                    bool onBorder = edgeDist >= 0f && edgeDist <= 2.6f;
                    float topSheen = (y > size * 0.72f) ? 0.08f : 0f;
                    float bevel = onBorder
                        ? (y >= size * 0.5f ? 1.0f : 0.88f)
                        : Mathf.Clamp01(0.84f + topSheen - (y < 6 ? 0.06f : 0f));

                    byte c = (byte)Mathf.RoundToInt(bevel * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var border = new Vector4(r, r, r, r);
            _slotFrameSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _slotFrameSprite.name = tex.name;
            return _slotFrameSprite;
        }

        /// <summary>Píldora 9-slice con borde sutil para contenedor/fondo de barras HP/ST.</summary>
        public static Sprite GetBarFrameSprite()
        {
            if (_barFrameSprite != null) return _barFrameSprite;
            const int w = 64;
            const int h = 28;
            const float r = 13f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_BarFrame"
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x < r ? r - x : (x > w - 1 - r ? x - (w - 1 - r) : 0f);
                    float dy = y < r ? r - y : (y > h - 1 - r ? y - (h - 1 - r) : 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(r - dist + 0.5f);
                    float inner = r - dist;
                    float shade = (inner <= 2.2f) ? 1.0f : 0.72f;
                    byte c = (byte)Mathf.RoundToInt(shade * 255f);
                    pixels[y * w + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var border = new Vector4(13, 12, 13, 12);
            _barFrameSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _barFrameSprite.name = tex.name;
            return _barFrameSprite;
        }

        /// <summary>Píldora con brillo superior sutil para el relleno de barras HP/ST.</summary>
        public static Sprite GetBarFillSprite()
        {
            if (_barFillSprite != null) return _barFillSprite;
            const int w = 64;
            const int h = 24;
            const float r = 11f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "UI_BarFill"
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float gloss = ny > 0.58f ? Mathf.Lerp(0.06f, 0.24f, (ny - 0.58f) / 0.42f) : 0f;
                float depth = ny < 0.30f ? Mathf.Lerp(0.14f, 0f, ny / 0.30f) : 0f;
                float shade = Mathf.Clamp01(0.92f + gloss - depth);
                byte c = (byte)Mathf.RoundToInt(shade * 255f);
                for (int x = 0; x < w; x++)
                {
                    float dx = x < r ? r - x : (x > w - 1 - r ? x - (w - 1 - r) : 0f);
                    float dy = y < r ? r - y : (y > h - 1 - r ? y - (h - 1 - r) : 0f);
                    float alpha = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * w + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var border = new Vector4(11, 8, 11, 8);
            _barFillSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _barFillSprite.name = tex.name;
            return _barFillSprite;
        }

        /// <summary>Ícono limpio 32×32 de corazón para la barra de Vida (HP).</summary>
        public static Sprite GetHeartIcon()
        {
            if (_heartIcon != null) return _heartIcon;
            const int size = 32;
            var tex = NewIconTex(size, "UI_Icon_Heart");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2.5f - 1.15f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x / (float)(size - 1)) * 2.4f - 1.2f) * 1.05f;
                    float ax = Mathf.Abs(nx);
                    // Smooth heart SDF approximation
                    float v = (ax * ax + ny * ny - 0.62f);
                    float heart = v * v * v - ax * ax * ny * ny * ny * 1.45f;
                    float alpha = Mathf.Clamp01(-heart * 6.5f + 0.5f);
                    // Clip clean lower-center lobes
                    if (ny < -0.95f) alpha = 0f;
                    if (alpha > 0.01f)
                    {
                        byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                        float sheen = (ny > 0.2f && nx < -0.1f) ? 1.0f : 0.90f;
                        byte c = (byte)Mathf.RoundToInt(sheen * 255f);
                        px[y * size + x] = new Color32(c, c, c, a);
                    }
                }
            }
            _heartIcon = FinalizeIcon(tex, px, size);
            return _heartIcon;
        }

        /// <summary>Ícono limpio 32×32 de rayo para la barra de Stamina (ST).</summary>
        public static Sprite GetBoltIcon()
        {
            if (_boltIcon != null) return _boltIcon;
            const int size = 32;
            var tex = NewIconTex(size, "UI_Icon_Bolt");
            var px = new Color32[size * size];
            Vector2[] poly =
            {
                new Vector2(18f, 29f),
                new Vector2(7f, 15f),
                new Vector2(15f, 15f),
                new Vector2(12f, 3f),
                new Vector2(25f, 18f),
                new Vector2(17f, 18f)
            };
            FillPolygonAA(px, size, poly, 255);
            _boltIcon = FinalizeIcon(tex, px, size);
            return _boltIcon;
        }

        /// <summary>
        /// Ícono procedural nítido 32×32 para categorías de ítem:
        /// consumable, weapon, mask, lockpick, loot, gear, misc.
        /// </summary>
        public static Sprite GetItemCategoryIcon(string category)
        {
            string key = string.IsNullOrEmpty(category) ? "misc" : category.Trim().ToLowerInvariant();
            if (ItemIconCache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int size = 32;
            var tex = NewIconTex(size, $"UI_ItemIcon_{key}");
            var px = new Color32[size * size];

            switch (key)
            {
                case "consumable":
                    // Botella / bebida limpia con cuello y banda de etiqueta
                    FillRoundedBox(px, size, 9f, 4f, 23f, 20f, 3f, 255);
                    FillRoundedBox(px, size, 12.5f, 20f, 19.5f, 25.5f, 1f, 255);
                    FillRoundedBox(px, size, 11.5f, 25.5f, 20.5f, 28.5f, 1f, 255);
                    ClearRect(px, size, 10.5f, 9.5f, 21.5f, 14.5f, 95);
                    break;

                case "weapon":
                    // Bate / fierro diagonal con empuñadura
                    DrawSegment(px, size, new Vector2(6f, 6f), new Vector2(13f, 13f), 1.9f, 240);
                    DrawSegment(px, size, new Vector2(12f, 12f), new Vector2(25.5f, 25.5f), 3.3f, 255);
                    FillCircle(px, size, new Vector2(5.5f, 5.5f), 2.3f, 255);
                    DrawSegment(px, size, new Vector2(11.5f, 14.5f), new Vector2(14.5f, 11.5f), 1.3f, 180);
                    break;

                case "mask":
                    // Máscara / pañuelo de cara con tiras y aberturas
                    Vector2[] maskPoly =
                    {
                        new Vector2(4f, 20f),
                        new Vector2(16f, 23f),
                        new Vector2(28f, 20f),
                        new Vector2(26f, 10f),
                        new Vector2(16f, 6f),
                        new Vector2(6f, 10f)
                    };
                    FillPolygonAA(px, size, maskPoly, 255);
                    DrawSegment(px, size, new Vector2(2f, 22f), new Vector2(6f, 19f), 1.2f, 220);
                    DrawSegment(px, size, new Vector2(30f, 22f), new Vector2(26f, 19f), 1.2f, 220);
                    ClearEllipse(px, size, 11.2f, 16.5f, 3.1f, 2.0f);
                    ClearEllipse(px, size, 20.8f, 16.5f, 3.1f, 2.0f);
                    break;

                case "lockpick":
                    // Ganzúa + tensor
                    DrawSegment(px, size, new Vector2(6f, 6f), new Vector2(20f, 20f), 1.8f, 255);
                    DrawSegment(px, size, new Vector2(20f, 20f), new Vector2(26f, 20.5f), 1.4f, 255);
                    DrawSegment(px, size, new Vector2(26f, 20.5f), new Vector2(27f, 24.5f), 1.3f, 255);
                    DrawSegment(px, size, new Vector2(12f, 5f), new Vector2(25f, 13f), 1.3f, 200);
                    DrawSegment(px, size, new Vector2(25f, 13f), new Vector2(28f, 11f), 1.3f, 200);
                    FillCircle(px, size, new Vector2(6f, 6f), 2.5f, 255);
                    break;

                case "loot":
                    // Diamante / botín robado
                    Vector2[] gemPoly =
                    {
                        new Vector2(10f, 25f),
                        new Vector2(22f, 25f),
                        new Vector2(28f, 18f),
                        new Vector2(16f, 5f),
                        new Vector2(4f, 18f)
                    };
                    FillPolygonAA(px, size, gemPoly, 255);
                    ClearLine(px, size, new Vector2(5.5f, 18f), new Vector2(26.5f, 18f), 1.0f, 120);
                    ClearLine(px, size, new Vector2(11.5f, 24.5f), new Vector2(16f, 6.5f), 0.9f, 120);
                    ClearLine(px, size, new Vector2(20.5f, 24.5f), new Vector2(16f, 6.5f), 0.9f, 120);
                    break;

                case "gear":
                    // Chaleco / escudo utilitario
                    Vector2[] vestPoly =
                    {
                        new Vector2(8f, 26f),
                        new Vector2(13f, 26f),
                        new Vector2(16f, 21f),
                        new Vector2(19f, 26f),
                        new Vector2(24f, 26f),
                        new Vector2(26f, 18f),
                        new Vector2(23f, 5f),
                        new Vector2(9f, 5f),
                        new Vector2(6f, 18f)
                    };
                    FillPolygonAA(px, size, vestPoly, 255);
                    ClearRect(px, size, 15.2f, 6f, 16.8f, 20f, 95);
                    ClearRect(px, size, 9.5f, 10.5f, 13.5f, 13.5f, 95);
                    ClearRect(px, size, 18.5f, 10.5f, 22.5f, 13.5f, 95);
                    break;

                default:
                    // Caja genérica (misc)
                    FillRoundedBox(px, size, 5f, 6f, 27f, 26f, 4f, 255);
                    ClearRect(px, size, 6f, 15.2f, 26f, 16.8f, 100);
                    ClearRect(px, size, 15.2f, 7f, 16.8f, 25f, 100);
                    break;
            }

            var sprite = FinalizeIcon(tex, px, size);
            ItemIconCache[key] = sprite;
            return sprite;
        }

        public static string ResolveItemCategoryKey(ItemSO item)
        {
            if (item == null) return "misc";
            if (item.GearSlot == GearSlot.FaceMask) return "mask";
            if (!string.IsNullOrEmpty(item.Id))
            {
                string id = item.Id.ToLowerInvariant();
                if (id.Contains("lockpick") || id.Contains("ganzua")) return "lockpick";
                if (id.Contains("mask") || id.Contains("masc") || id.Contains("bandana")) return "mask";
            }
            if (item is ConsumableItemSO) return "consumable";
            if (item.Category == ItemCategory.Weapon) return "weapon";
            if (item.IsStolenGoods || item.Category == ItemCategory.StolenLoot) return "loot";
            switch (item.Category)
            {
                case ItemCategory.Food:
                case ItemCategory.Drink:
                case ItemCategory.Vice:
                    return "consumable";
                case ItemCategory.Tool:
                    return "lockpick";
                case ItemCategory.Gear:
                case ItemCategory.CampUpgrade:
                case ItemCategory.Vehicle:
                    return "gear";
                default:
                    return "misc";
            }
        }

        public static Color GetItemCategoryColor(string categoryKey)
        {
            switch ((categoryKey ?? "misc").Trim().ToLowerInvariant())
            {
                case "consumable": return new Color(0.32f, 0.88f, 0.56f, 1f);
                case "weapon":     return new Color(0.96f, 0.42f, 0.34f, 1f);
                case "mask":       return new Color(0.76f, 0.56f, 0.98f, 1f);
                case "lockpick":   return new Color(0.96f, 0.78f, 0.24f, 1f);
                case "loot":       return new Color(1.00f, 0.54f, 0.22f, 1f);
                case "gear":       return new Color(0.36f, 0.74f, 0.98f, 1f);
                default:           return new Color(0.78f, 0.84f, 0.92f, 1f);
            }
        }

        private static Texture2D NewIconTex(int size, string name)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };
        }

        private static Sprite FinalizeIcon(Texture2D tex, Color32[] pixels, int size)
        {
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.name = tex.name;
            return sp;
        }

        private static void BlendPixel(Color32[] px, int size, int x, int y, byte alpha)
        {
            if (x < 0 || x >= size || y < 0 || y >= size || alpha == 0) return;
            int idx = y * size + x;
            if (alpha > px[idx].a) px[idx] = new Color32(255, 255, 255, alpha);
        }

        private static void FillCircle(Color32[] px, int size, Vector2 center, float radius, byte maxAlpha)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    float a = Mathf.Clamp01(radius - d + 0.6f);
                    BlendPixel(px, size, x, y, (byte)Mathf.RoundToInt(a * maxAlpha));
                }
            }
        }

        private static void DrawSegment(Color32[] px, int size, Vector2 a, Vector2 b, float radius, byte maxAlpha)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
                    float d = Vector2.Distance(p, a + ab * t);
                    float alpha = Mathf.Clamp01(radius - d + 0.6f);
                    if (alpha > 0f) BlendPixel(px, size, x, y, (byte)Mathf.RoundToInt(alpha * maxAlpha));
                }
            }
        }

        private static void ClearLine(Color32[] px, int size, Vector2 a, Vector2 b, float radius, byte factor)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
                    float d = Vector2.Distance(p, a + ab * t);
                    if (d <= radius)
                    {
                        int idx = y * size + x;
                        px[idx].a = (byte)((px[idx].a * factor) / 255);
                    }
                }
            }
        }

        private static void FillRoundedBox(Color32[] px, int size, float minX, float minY, float maxX, float maxY, float radius, byte maxAlpha)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x < minX + radius ? (minX + radius) - x : (x > maxX - radius ? x - (maxX - radius) : 0f);
                    float dy = y < minY + radius ? (minY + radius) - y : (y > maxY - radius ? y - (maxY - radius) : 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.6f);
                    if (a > 0f) BlendPixel(px, size, x, y, (byte)Mathf.RoundToInt(a * maxAlpha));
                }
            }
        }

        private static void ClearRect(Color32[] px, int size, float minX, float minY, float maxX, float maxY, byte keepFactor)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x >= minX && x <= maxX && y >= minY && y <= maxY)
                    {
                        int idx = y * size + x;
                        px[idx].a = (byte)((px[idx].a * keepFactor) / 255);
                    }
                }
            }
        }

        private static void ClearEllipse(Color32[] px, int size, float cx, float cy, float rx, float ry)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float d = dx * dx + dy * dy;
                    if (d <= 1.0f)
                    {
                        int idx = y * size + x;
                        float fade = Mathf.Clamp01((d - 0.7f) / 0.3f);
                        px[idx].a = (byte)Mathf.RoundToInt(px[idx].a * fade * 0.25f);
                    }
                }
            }
        }

        private static void FillPolygonAA(Color32[] px, int size, Vector2[] poly, byte maxAlpha)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 2; sy++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float pxS = x + (sx * 0.5f - 0.25f);
                            float pyS = y + (sy * 0.5f - 0.25f);
                            if (PointInPolygon(pxS, pyS, poly)) hits++;
                        }
                    }
                    if (hits > 0)
                    {
                        BlendPixel(px, size, x, y, (byte)((maxAlpha * hits) / 4));
                    }
                }
            }
        }

        private static bool PointInPolygon(float x, float y, Vector2[] poly)
        {
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if (((poly[i].y > y) != (poly[j].y > y)) &&
                    (x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }
    }
}
