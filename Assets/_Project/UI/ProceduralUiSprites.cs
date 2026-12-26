using System.Collections.Generic;
using UnityEngine;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Genera y cachea sprites 9-slice con bordes redondeados suaves (anti-aliased),
    /// círculos y fondos con gradiente para dar acabado moderno a la UI procedural.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ProceduralUiSprites
    {
        private static readonly Dictionary<int, Sprite> RoundedCache = new Dictionary<int, Sprite>();
        private static Sprite _circleSprite;
        private static Sprite _wallpaperSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RoundedCache.Clear();
            _circleSprite = null;
            _wallpaperSprite = null;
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
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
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
            Color bottom = new Color(0.06f, 0.08f, 0.14f, 1f);
            Color mid = new Color(0.10f, 0.16f, 0.27f, 1f);
            Color top = new Color(0.18f, 0.12f, 0.26f, 1f);
            Color glow = new Color(0.95f, 0.62f, 0.16f, 0.18f);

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
    }
}
