using System.Collections.Generic;
using UnityEngine;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Genera y cachea sprites procedurales para la identidad visual "Croto / Villero Estilizado":
    /// 9-slice redondeados, círculos, wallpaper nocturno, vidrio roto en esquina, cinta aisladora/duct-tape,
    /// cartón corrugado mojado, pizarra de almacén y fieltro gastado de garito.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ProceduralUiSprites
    {
        private static readonly Dictionary<int, Sprite> RoundedCache = new Dictionary<int, Sprite>();
        private static Sprite _circleSprite;
        private static Sprite _wallpaperSprite;
        private static Sprite _screenCrackSprite;
        private static Sprite _ductTapeSprite;
        private static Sprite _wetCardboardSprite;
        private static Sprite _chalkboardSprite;
        private static Sprite _wornFeltSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RoundedCache.Clear();
            _circleSprite = null;
            _wallpaperSprite = null;
            _screenCrackSprite = null;
            _ductTapeSprite = null;
            _wetCardboardSprite = null;
            _chalkboardSprite = null;
            _wornFeltSprite = null;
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
    }
}
