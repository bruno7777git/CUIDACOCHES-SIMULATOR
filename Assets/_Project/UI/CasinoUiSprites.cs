using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Gameplay.Gambling;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Sprites procedurales nítidos para la UI visual de Casino del Garito:
    /// 7 símbolos de Tragaperras (96x96), frente/dorso de cartas de Blackjack (96x136),
    /// 4 palos de baraja (48x48), fichas circulares (96x96) y utilidades de iluminación.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CasinoUiSprites
    {
        public const int SlotIconSize = 96;
        public const int CardWidth = 96;
        public const int CardHeight = 136;
        public const int SuitSize = 48;
        public const int ChipSize = 96;

        private static readonly Dictionary<SlotSymbol, Sprite> SlotSymbolCache = new Dictionary<SlotSymbol, Sprite>();
        private static readonly Dictionary<PlayingCardSuit, Sprite> SuitCache = new Dictionary<PlayingCardSuit, Sprite>();
        private static readonly Dictionary<uint, Sprite> ChipCache = new Dictionary<uint, Sprite>();

        private static Sprite _cardFrontSprite;
        private static Sprite _cardBackSprite;
        private static Sprite _verticalFadeSprite;
        private static Sprite _neonBulbSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            foreach (var kv in SlotSymbolCache) DestroySprite(kv.Value);
            SlotSymbolCache.Clear();
            foreach (var kv in SuitCache) DestroySprite(kv.Value);
            SuitCache.Clear();
            foreach (var kv in ChipCache) DestroySprite(kv.Value);
            ChipCache.Clear();
            DestroySprite(_cardFrontSprite);
            _cardFrontSprite = null;
            DestroySprite(_cardBackSprite);
            _cardBackSprite = null;
            DestroySprite(_verticalFadeSprite);
            _verticalFadeSprite = null;
            DestroySprite(_neonBulbSprite);
            _neonBulbSprite = null;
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

        public static Sprite GetSlotSymbolSprite(SlotSymbol symbol)
        {
            if (SlotSymbolCache.TryGetValue(symbol, out var cached) && cached != null) return cached;

            const int s = SlotIconSize;
            var buf = new Color[s * s];

            switch (symbol)
            {
                case SlotSymbol.Limon: DrawLimon(buf, s); break;
                case SlotSymbol.Birra: DrawBirra(buf, s); break;
                case SlotSymbol.Pucho: DrawPucho(buf, s); break;
                case SlotSymbol.Auto: DrawAuto(buf, s); break;
                case SlotSymbol.LlaveValet: DrawLlaveValet(buf, s); break;
                case SlotSymbol.Billete: DrawBillete(buf, s); break;
                default: DrawSevenCroto(buf, s); break;
            }

            var sprite = CreateSprite(buf, s, s, $"Casino_Slot_{symbol}");
            SlotSymbolCache[symbol] = sprite;
            return sprite;
        }

        public static Sprite GetCardFrontSprite()
        {
            if (_cardFrontSprite != null) return _cardFrontSprite;

            const int w = CardWidth;
            const int h = CardHeight;
            const float r = 10f;
            var buf = new Color[w * h];

            Color borderCol = new Color(0.55f, 0.50f, 0.43f, 1f);
            Color innerRim = new Color(0.90f, 0.87f, 0.80f, 1f);
            Color topIvory = new Color(0.99f, 0.98f, 0.94f, 1f);
            Color botIvory = new Color(0.92f, 0.89f, 0.82f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ty = y / (float)(h - 1);
                Color face = Color.Lerp(botIvory, topIvory, ty);
                for (int x = 0; x < w; x++)
                {
                    float d = SdRoundedBox(x - (w - 1) * 0.5f, y - (h - 1) * 0.5f, (w - 3f) * 0.5f, (h - 3f) * 0.5f, r);
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) continue;

                    Color c = face;
                    if (d > -2.0f) c = borderCol;
                    else if (d > -3.5f) c = innerRim;
                    else
                    {
                        float sheen = Mathf.Exp(-Mathf.Pow(((x / (float)w) + (1f - ty) - 0.55f) * 2.5f, 2f)) * 0.04f;
                        c = new Color(Mathf.Clamp01(c.r + sheen), Mathf.Clamp01(c.g + sheen), Mathf.Clamp01(c.b + sheen), 1f);
                    }
                    c.a = a;
                    buf[y * w + x] = c;
                }
            }

            var sprite = CreateSprite(buf, w, h, "Casino_CardFront", new Vector4(12f, 12f, 12f, 12f));
            _cardFrontSprite = sprite;
            return sprite;
        }

        public static Sprite GetCardBackSprite()
        {
            if (_cardBackSprite != null) return _cardBackSprite;

            const int w = CardWidth;
            const int h = CardHeight;
            const float r = 10f;
            var buf = new Color[w * h];

            Color ivory = new Color(0.95f, 0.92f, 0.85f, 1f);
            Color outerBorder = new Color(0.42f, 0.14f, 0.16f, 1f);
            Color deepRed = new Color(0.46f, 0.07f, 0.11f, 1f);
            Color midRed = new Color(0.62f, 0.11f, 0.16f, 1f);
            Color gold = new Color(0.93f, 0.74f, 0.28f, 1f);
            Color goldSoft = new Color(0.82f, 0.62f, 0.22f, 0.55f);

            for (int y = 0; y < h; y++)
            {
                float ty = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float px = x - (w - 1) * 0.5f;
                    float py = y - (h - 1) * 0.5f;
                    float d = SdRoundedBox(px, py, (w - 3f) * 0.5f, (h - 3f) * 0.5f, r);
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) continue;

                    Color c;
                    if (d > -1.8f) c = outerBorder;
                    else if (d > -6.5f) c = ivory;
                    else
                    {
                        float dIn = SdRoundedBox(px, py, (w - 17f) * 0.5f, (h - 17f) * 0.5f, 5f);
                        float distNorm = Mathf.Clamp01(Mathf.Sqrt(px * px + py * py) / 68f);
                        c = Color.Lerp(midRed, deepRed, distNorm);

                        if (Mathf.Abs(dIn) < 1.2f || Mathf.Abs(dIn + 3.2f) < 0.7f)
                        {
                            c = gold;
                        }
                        else if (dIn < -3.2f)
                        {
                            // Repeating golden diamond lattice pattern
                            float u = (px + py) * 0.11f;
                            float v = (px - py) * 0.11f;
                            float fu = Mathf.Abs(u - Mathf.Round(u));
                            float fv = Mathf.Abs(v - Mathf.Round(v));
                            if (fu < 0.08f || fv < 0.08f)
                            {
                                c = BlendOver(c, goldSoft);
                            }
                            else if (fu > 0.36f && fv > 0.36f)
                            {
                                float diamond = (0.5f - fu) + (0.5f - fv);
                                if (diamond < 0.22f)
                                {
                                    c = BlendOver(c, new Color(gold.r, gold.g, gold.b, 0.42f));
                                }
                            }

                            // Center medallion
                            float cd = (Mathf.Abs(px) / 14f) + (Mathf.Abs(py) / 20f);
                            if (cd < 1.0f && cd > 0.80f) c = gold;
                            else if (cd <= 0.80f)
                            {
                                c = Color.Lerp(new Color(0.32f, 0.05f, 0.08f, 1f), gold, cd < 0.32f ? 0.85f : 0f);
                            }
                        }
                        else
                        {
                            c = Color.Lerp(deepRed, new Color(0.30f, 0.04f, 0.07f, 1f), ty * 0.2f);
                        }
                    }

                    c.a = a;
                    buf[y * w + x] = c;
                }
            }

            var sprite = CreateSprite(buf, w, h, "Casino_CardBack", new Vector4(12f, 12f, 12f, 12f));
            _cardBackSprite = sprite;
            return sprite;
        }

        /// <summary>
        /// Palo de carta en blanco puro con alfa suave para teñir según color (carbón / carmesí).
        /// </summary>
        public static Sprite GetSuitSprite(PlayingCardSuit suit)
        {
            if (SuitCache.TryGetValue(suit, out var cached) && cached != null) return cached;

            const int s = SuitSize;
            var buf = new Color[s * s];
            float cx = (s - 1) * 0.5f;
            float cy = (s - 1) * 0.5f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    // Normalized coords in [-1, 1], y up
                    float nx = (x - cx) / (s * 0.44f);
                    float ny = (y - cy) / (s * 0.44f);
                    float a = 0f;

                    switch (suit)
                    {
                        case PlayingCardSuit.Diamonds:
                            {
                                float dx = Mathf.Abs(nx) * 1.18f;
                                float dy = Mathf.Abs(ny) * 0.96f;
                                float d = (dx + dy) - 0.95f;
                                a = Mathf.Clamp01(-d * 14f + 0.5f);
                                break;
                            }
                        case PlayingCardSuit.Hearts:
                            {
                                float d = SdHeart(nx * 1.05f, (ny + 0.56f) * 1.0f);
                                a = Mathf.Clamp01(-d * 16f + 0.5f);
                                break;
                            }
                        case PlayingCardSuit.Spades:
                            {
                                // Inverted heart rotated 180 deg + flared stem
                                float hDist = SdHeart(nx * 1.08f, (-ny + 0.92f) * 1.02f);
                                float stemHalf = 0.09f + Mathf.Clamp01((-ny - 0.25f) * 0.75f) * 0.24f;
                                float stemDist = (ny < 0.15f && ny > -0.96f)
                                    ? Mathf.Abs(nx) - stemHalf
                                    : 1f;
                                float d = Mathf.Min(hDist, stemDist);
                                a = Mathf.Clamp01(-d * 16f + 0.5f);
                                break;
                            }
                        case PlayingCardSuit.Clubs:
                            {
                                float dTop = Vector2.Distance(new Vector2(nx, ny), new Vector2(0f, 0.36f)) - 0.42f;
                                float dLeft = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.42f, -0.12f)) - 0.40f;
                                float dRight = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.42f, -0.12f)) - 0.40f;
                                float dCenter = Vector2.Distance(new Vector2(nx, ny), new Vector2(0f, -0.02f)) - 0.28f;
                                float stemHalf = 0.09f + Mathf.Clamp01((-ny - 0.26f) * 0.75f) * 0.24f;
                                float stemDist = (ny < -0.08f && ny > -0.96f)
                                    ? Mathf.Abs(nx) - stemHalf
                                    : 1f;
                                float d = Mathf.Min(Mathf.Min(dTop, dLeft), Mathf.Min(dRight, Mathf.Min(dCenter, stemDist)));
                                a = Mathf.Clamp01(-d * 16f + 0.5f);
                                break;
                            }
                    }

                    if (a > 0f)
                    {
                        buf[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                }
            }

            var sprite = CreateSprite(buf, s, s, $"Casino_Suit_{suit}");
            SuitCache[suit] = sprite;
            return sprite;
        }

        public static Sprite GetChipSprite(Color baseColor)
        {
            Color32 c32 = baseColor;
            uint key = ((uint)c32.r << 24) | ((uint)c32.g << 16) | ((uint)c32.b << 8) | c32.a;
            if (ChipCache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int s = ChipSize;
            var buf = new Color[s * s];
            float cx = (s - 1) * 0.5f;
            float cy = (s - 1) * 0.5f;
            float outerR = s * 0.47f;
            float midR = s * 0.34f;
            float innerR = s * 0.30f;

            Color darkEdge = new Color(baseColor.r * 0.45f, baseColor.g * 0.45f, baseColor.b * 0.45f, 1f);
            Color lightBody = Color.Lerp(baseColor, Color.white, 0.22f);
            Color cream = new Color(0.96f, 0.94f, 0.88f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(outerR - r + 0.6f);
                    if (a <= 0f) continue;

                    float angle = Mathf.Atan2(dy, dx);
                    // 8 alternating white edge stripes
                    float sector = Mathf.Repeat((angle + Mathf.PI) / (Mathf.PI * 2f) * 8f, 1f);
                    bool isStripe = sector < 0.36f;

                    Color c = baseColor;
                    if (r > outerR - 2.6f)
                    {
                        c = darkEdge;
                    }
                    else if (r > midR)
                    {
                        c = isStripe ? cream : baseColor;
                        float rimShade = Mathf.Clamp01((r - midR) / (outerR - midR)) * 0.16f;
                        c = Color.Lerp(c, Color.black, rimShade);
                    }
                    else if (r > innerR)
                    {
                        c = Color.Lerp(cream, baseColor, 0.18f);
                    }
                    else
                    {
                        // Subtle radial brightness inside medallion
                        float innerGrad = Mathf.Clamp01(1f - r / innerR) * 0.18f;
                        c = Color.Lerp(baseColor, lightBody, innerGrad);
                        // Tiny dashed gold inner border
                        if (r > innerR - 3.0f && sector < 0.6f)
                        {
                            c = Color.Lerp(c, new Color(0.96f, 0.86f, 0.55f, 1f), 0.7f);
                        }
                    }

                    // Top-left bevel sheen
                    float hl = Mathf.Clamp01((-dx + dy) / (s * 0.9f)) * 0.16f;
                    c = new Color(
                        Mathf.Clamp01(c.r + hl),
                        Mathf.Clamp01(c.g + hl),
                        Mathf.Clamp01(c.b + hl),
                        a);
                    buf[y * s + x] = c;
                }
            }

            var sprite = CreateSprite(buf, s, s, $"Casino_Chip_{c32.r}_{c32.g}_{c32.b}");
            ChipCache[key] = sprite;
            return sprite;
        }

        /// <summary>Gradiente vertical oscuro→transparente (para sombreado cilíndrico de rodillos).</summary>
        public static Sprite GetVerticalGradientSprite()
        {
            if (_verticalFadeSprite != null) return _verticalFadeSprite;
            const int w = 8;
            const int h = 64;
            var buf = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                float a = Mathf.Pow(t, 1.8f);
                for (int x = 0; x < w; x++) buf[y * w + x] = new Color(0f, 0f, 0f, a);
            }
            _verticalFadeSprite = CreateSprite(buf, w, h, "Casino_VerticalFade");
            return _verticalFadeSprite;
        }

        /// <summary>Foco LED redondo con halo suave para la marquesina de la tragaperras.</summary>
        public static Sprite GetNeonBulbSprite()
        {
            if (_neonBulbSprite != null) return _neonBulbSprite;
            const int s = 32;
            var buf = new Color[s * s];
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / (s * 0.48f);
                    float core = Mathf.Clamp01((0.46f - d) * 6f + 0.5f);
                    float halo = Mathf.Clamp01(1f - d);
                    float a = Mathf.Clamp01(core + halo * halo * 0.55f);
                    if (a > 0f) buf[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _neonBulbSprite = CreateSprite(buf, s, s, "Casino_NeonBulb");
            return _neonBulbSprite;
        }

        // -----------------------------------------------------------------
        // Dibujadores de los 7 símbolos de Tragaperras (96x96)
        // -----------------------------------------------------------------

        private static void DrawLimon(Color[] buf, int s)
        {
            // Soft warm halo
            FillRadialGlow(buf, s, 48f, 46f, 42f, new Color(1f, 0.90f, 0.25f, 0.22f));

            // Stem
            DrawThickSegment(buf, s, 51f, 67f, 55f, 80f, 2.4f, new Color(0.36f, 0.23f, 0.10f, 1f));

            // Green leaf top-right
            Color leafDark = new Color(0.11f, 0.36f, 0.12f, 1f);
            Color leafMain = new Color(0.24f, 0.72f, 0.24f, 1f);
            Color leafHi = new Color(0.55f, 0.90f, 0.38f, 1f);
            FillRotatedEllipse(buf, s, 66f, 75f, 14f, 7.5f, 0.45f, leafDark, 0f);
            FillRotatedEllipse(buf, s, 66f, 75f, 11.5f, 5.2f, 0.45f, leafMain, 0f);
            FillRotatedEllipse(buf, s, 65f, 76.5f, 7f, 2.2f, 0.45f, leafHi, 0f);
            DrawThickSegment(buf, s, 56f, 71f, 74f, 79f, 0.9f, leafDark);

            // Lemon body tilted -25 deg with pointed ends
            Color outline = new Color(0.34f, 0.24f, 0.04f, 1f);
            Color yellowBase = new Color(0.99f, 0.85f, 0.12f, 1f);
            Color yellowDeep = new Color(0.88f, 0.62f, 0.05f, 1f);
            Color yellowHi = new Color(1f, 0.98f, 0.72f, 1f);

            float cx = 46f, cy = 44f;
            float cos = Mathf.Cos(0.42f);
            float sin = Mathf.Sin(0.42f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float rx = dx * cos - dy * sin;
                    float ry = dx * sin + dy * cos;

                    // Pinch ends slightly to look like a real lemon
                    float pinch = 1f + Mathf.Pow(Mathf.Abs(rx) / 34f, 2.6f) * 0.42f;
                    float normD = Mathf.Sqrt((rx / 32f) * (rx / 32f) + (ry * pinch / 23f) * (ry * pinch / 23f));
                    // Add lemon nipples at left/right tips
                    float tipL = Vector2.Distance(new Vector2(rx, ry), new Vector2(-31f, 0f)) / 7.5f;
                    float tipR = Vector2.Distance(new Vector2(rx, ry), new Vector2(31f, 0f)) / 7.5f;
                    float d = Mathf.Min(normD, Mathf.Min(tipL, tipR));

                    if (d < 1.12f)
                    {
                        float a = Mathf.Clamp01((1.12f - d) * 14f);
                        Color col = d > 1.0f
                            ? outline
                            : Color.Lerp(yellowBase, yellowDeep, Mathf.Clamp01((-ry + 8f) / 28f));

                        if (d <= 0.96f)
                        {
                            // Glossy highlight arc top-left
                            float hiD = Vector2.Distance(new Vector2(rx / 1.8f, ry), new Vector2(-4f, 10f));
                            if (hiD < 6f) col = Color.Lerp(col, yellowHi, Mathf.Clamp01(1f - hiD / 6f) * 0.72f);
                            // Subtle pore dots
                            if (((x * 17 + y * 31) % 53) == 0 && ry < 4f)
                                col = Color.Lerp(col, yellowDeep, 0.35f);
                        }

                        col.a = a;
                        BlendOverBuf(buf, s, x, y, col);
                    }
                }
            }
        }

        private static void DrawBirra(Color[] buf, int s)
        {
            FillRadialGlow(buf, s, 46f, 46f, 42f, new Color(1f, 0.72f, 0.16f, 0.20f));

            Color outline = new Color(0.24f, 0.14f, 0.05f, 1f);
            Color glassEdge = new Color(0.86f, 0.93f, 0.98f, 0.92f);
            Color beerTop = new Color(0.99f, 0.77f, 0.14f, 1f);
            Color beerBot = new Color(0.80f, 0.44f, 0.05f, 1f);
            Color foam = new Color(0.99f, 0.98f, 0.94f, 1f);
            Color foamShade = new Color(0.86f, 0.84f, 0.78f, 1f);

            // Handle on right side
            FillRing(buf, s, 63f, 40f, 16f, 9f, outline);
            FillRing(buf, s, 63f, 40f, 13.5f, 11.5f, glassEdge);
            // Cut handle overlap inside mug area later

            // Mug outer outline & body
            FillRoundedRect(buf, s, 42f, 40f, 46f, 58f, 7f, outline);
            FillRoundedRect(buf, s, 42f, 40f, 40f, 52f, 5f, glassEdge);

            // Golden beer fill
            for (int y = 18; y <= 63; y++)
            {
                float ty = (y - 18f) / 45f;
                Color bCol = Color.Lerp(beerBot, beerTop, ty);
                for (int x = 25; x <= 59; x++)
                {
                    // Vertical ribs
                    float rib = Mathf.Sin((x - 42f) * 0.52f) * 0.10f;
                    Color c = new Color(
                        Mathf.Clamp01(bCol.r + rib),
                        Mathf.Clamp01(bCol.g + rib * 0.85f),
                        Mathf.Clamp01(bCol.b + rib * 0.4f),
                        1f);
                    BlendOverBuf(buf, s, x, y, c);
                }
            }

            // Glass highlight stripe
            FillRoundedRect(buf, s, 30f, 40f, 4.5f, 38f, 2f, new Color(1f, 1f, 1f, 0.45f));

            // Carbonation bubbles
            FillCircle(buf, s, 36f, 30f, 2.0f, new Color(1f, 0.96f, 0.75f, 0.85f));
            FillCircle(buf, s, 46f, 46f, 2.6f, new Color(1f, 0.96f, 0.75f, 0.85f));
            FillCircle(buf, s, 52f, 35f, 1.8f, new Color(1f, 0.96f, 0.75f, 0.85f));
            FillCircle(buf, s, 41f, 54f, 2.0f, new Color(1f, 0.96f, 0.75f, 0.85f));

            // Foam crown outline + white puffs
            float[] fx = { 26f, 36f, 47f, 57f, 32f, 44f, 53f };
            float[] fy = { 66f, 70f, 72f, 67f, 76f, 78f, 74f };
            float[] fr = { 10.5f, 12f, 13f, 10.5f, 10f, 11f, 9f };
            for (int i = 0; i < fx.Length; i++) FillCircle(buf, s, fx[i], fy[i], fr[i] + 2.5f, outline);
            FillRoundedRect(buf, s, 29f, 56f, 8f, 18f, 4f, outline); // drip outline
            for (int i = 0; i < fx.Length; i++) FillCircle(buf, s, fx[i], fy[i], fr[i], i < 4 ? foamShade : foam);
            FillRoundedRect(buf, s, 42f, 67f, 40f, 10f, 4f, foam);
            FillRoundedRect(buf, s, 29f, 56f, 5f, 16f, 2.5f, foam); // white drip
            FillCircle(buf, s, 44f, 78f, 7.5f, Color.white);
            FillCircle(buf, s, 32f, 76f, 6.5f, Color.white);
        }

        private static void DrawPucho(Color[] buf, int s)
        {
            FillRadialGlow(buf, s, 70f, 56f, 26f, new Color(1f, 0.36f, 0.12f, 0.25f));

            // Smoke wisps curling upward from tip
            for (float t = 0f; t < 1f; t += 0.01f)
            {
                float x1 = 73f + Mathf.Sin(t * 7.5f) * (5f + t * 5f);
                float y1 = 56f + t * 32f;
                float r1 = 2.0f + t * 4.5f;
                float a1 = (1f - t) * 0.45f;
                FillCircle(buf, s, x1, y1, r1, new Color(0.84f, 0.86f, 0.90f, a1));

                float x2 = 76f + Mathf.Cos(t * 6.2f + 0.8f) * (4f + t * 7f);
                float y2 = 59f + t * 28f;
                float r2 = 1.6f + t * 3.8f;
                float a2 = (1f - t) * 0.35f;
                FillCircle(buf, s, x2, y2, r2, new Color(0.75f, 0.78f, 0.82f, a2));
            }

            // Diagonal cigarette from (14,22) to (74,54)
            Color outline = new Color(0.18f, 0.14f, 0.12f, 1f);
            Color filter = new Color(0.88f, 0.50f, 0.16f, 1f);
            Color filterShade = new Color(0.72f, 0.36f, 0.09f, 1f);
            Color goldBand = new Color(0.95f, 0.80f, 0.30f, 1f);
            Color paper = new Color(0.97f, 0.96f, 0.93f, 1f);
            Color paperShade = new Color(0.80f, 0.78f, 0.74f, 1f);
            Color ash = new Color(0.36f, 0.36f, 0.38f, 1f);
            Color ember = new Color(1f, 0.30f, 0.08f, 1f);
            Color emberCore = new Color(1f, 0.85f, 0.25f, 1f);

            Vector2 a = new Vector2(14f, 24f);
            Vector2 b = new Vector2(74f, 52f);
            Vector2 dir = (b - a).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float len = Vector2.Distance(a, b);
            const float halfThick = 9.0f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x, y) - a;
                    float proj = Vector2.Dot(p, dir);
                    float dist = Vector2.Dot(p, perp);
                    float ad = Mathf.Abs(dist);

                    if (proj >= -2.5f && proj <= len + 4f && ad <= halfThick + 2.2f)
                    {
                        float alpha = Mathf.Clamp01((halfThick + 2.2f - ad) * 1.6f);
                        alpha *= Mathf.Clamp01(proj + 2.5f);
                        alpha *= Mathf.Clamp01(len + 4f - proj);

                        Color col;
                        if (proj < 0f || proj > len + 1.8f || ad > halfThick)
                        {
                            col = outline;
                        }
                        else
                        {
                            float tLen = proj / len;
                            float shadeT = Mathf.Clamp01((-dist + halfThick) / (halfThick * 2f));
                            if (tLen < 0.32f)
                            {
                                col = Color.Lerp(filter, filterShade, shadeT * 0.75f);
                                if (((x * 13 + y * 29) % 19) == 0)
                                    col = Color.Lerp(col, new Color(0.98f, 0.76f, 0.44f, 1f), 0.45f);
                            }
                            else if (tLen < 0.35f)
                            {
                                col = goldBand;
                            }
                            else if (tLen < 0.87f)
                            {
                                col = Color.Lerp(paper, paperShade, shadeT * 0.75f);
                                if ((Mathf.FloorToInt(proj) % 7) == 0)
                                    col = Color.Lerp(col, paperShade, 0.25f);
                            }
                            else if (tLen < 0.94f)
                            {
                                col = ash;
                                if (((x * 7 + y * 11) % 5) == 0) col = Color.Lerp(ash, Color.white, 0.28f);
                            }
                            else
                            {
                                float coreD = Mathf.Abs(dist) / halfThick;
                                col = Color.Lerp(emberCore, ember, coreD);
                            }
                        }

                        col.a = alpha;
                        BlendOverBuf(buf, s, x, y, col);
                    }
                }
            }
        }

        private static void DrawAuto(Color[] buf, int s)
        {
            FillRadialGlow(buf, s, 48f, 44f, 44f, new Color(0.25f, 0.78f, 1f, 0.18f));

            Color outline = new Color(0.10f, 0.12f, 0.16f, 1f);
            Color body = new Color(0.90f, 0.22f, 0.20f, 1f);
            Color bodyHi = new Color(1f, 0.48f, 0.42f, 1f);
            Color bodyShade = new Color(0.58f, 0.10f, 0.10f, 1f);
            Color window = new Color(0.18f, 0.32f, 0.45f, 1f);
            Color winGlint = new Color(0.75f, 0.92f, 1f, 0.65f);
            Color chrome = new Color(0.86f, 0.90f, 0.94f, 1f);
            Color tire = new Color(0.12f, 0.12f, 0.14f, 1f);
            Color headlight = new Color(1f, 0.94f, 0.45f, 1f);

            // Ground shadow
            FillEllipse(buf, s, 48f, 22f, 40f, 5f, new Color(0f, 0f, 0f, 0.45f));

            // Headlight beam cone to the right
            for (int y = 26; y <= 46; y++)
            {
                for (int x = 80; x < s; x++)
                {
                    float tx = (x - 80f) / 16f;
                    float spread = 4f + tx * 8f;
                    if (Mathf.Abs(y - 36f) < spread)
                        BlendOverBuf(buf, s, x, y, new Color(1f, 0.96f, 0.55f, (1f - tx) * 0.32f));
                }
            }

            // Cabin silhouette (classic sedan)
            FillRoundedRect(buf, s, 44f, 56f, 48f, 28f, 10f, outline);
            // Lower body
            FillRoundedRect(buf, s, 48f, 38f, 82f, 26f, 8f, outline);

            // Painted body & cabin
            FillRoundedRect(buf, s, 44f, 56f, 43f, 23f, 8f, body);
            FillRoundedRect(buf, s, 48f, 38f, 77f, 21f, 6f, body);
            // Top shine & lower shade
            FillRoundedRect(buf, s, 48f, 45f, 72f, 4.5f, 2f, bodyHi);
            FillRoundedRect(buf, s, 48f, 32f, 72f, 6f, 2f, bodyShade);

            // Windows
            FillRoundedRect(buf, s, 35f, 57f, 18f, 13f, 3f, window);
            FillRoundedRect(buf, s, 54f, 57f, 17f, 13f, 3f, window);
            // Window glare streaks
            DrawThickSegment(buf, s, 30f, 52f, 39f, 62f, 1.5f, winGlint);
            DrawThickSegment(buf, s, 49f, 52f, 57f, 62f, 1.5f, winGlint);

            // Chrome bumpers & door line
            FillRoundedRect(buf, s, 10f, 31f, 10f, 6f, 2.5f, chrome);
            FillRoundedRect(buf, s, 85f, 31f, 10f, 6f, 2.5f, chrome);
            FillRoundedRect(buf, s, 50f, 40f, 8f, 2.5f, 1f, chrome); // handle
            DrawThickSegment(buf, s, 45f, 31f, 45f, 49f, 0.9f, bodyShade);

            // Headlight & tail light
            FillCircle(buf, s, 84f, 39f, 4.2f, headlight);
            FillCircle(buf, s, 12f, 39f, 3.6f, new Color(1f, 0.30f, 0.25f, 1f));

            // Two chunky tires with chrome hubcaps
            FillCircle(buf, s, 27f, 28f, 13.5f, outline);
            FillCircle(buf, s, 27f, 28f, 11.5f, tire);
            FillCircle(buf, s, 27f, 28f, 6.0f, chrome);
            FillCircle(buf, s, 27f, 28f, 2.8f, bodyShade);

            FillCircle(buf, s, 69f, 28f, 13.5f, outline);
            FillCircle(buf, s, 69f, 28f, 11.5f, tire);
            FillCircle(buf, s, 69f, 28f, 6.0f, chrome);
            FillCircle(buf, s, 69f, 28f, 2.8f, bodyShade);
        }

        private static void DrawLlaveValet(Color[] buf, int s)
        {
            FillRadialGlow(buf, s, 46f, 48f, 42f, new Color(1f, 0.84f, 0.22f, 0.22f));

            Color outline = new Color(0.32f, 0.20f, 0.04f, 1f);
            Color gold = new Color(0.98f, 0.78f, 0.16f, 1f);
            Color goldHi = new Color(1f, 0.96f, 0.62f, 1f);
            Color goldShade = new Color(0.76f, 0.50f, 0.06f, 1f);

            // Key drawn diagonally from bottom-left bow (28,32) to top-right teeth (76,74)
            Vector2 bow = new Vector2(28f, 32f);
            Vector2 tip = new Vector2(76f, 72f);
            Vector2 dir = (tip - bow).normalized;
            Vector2 toothDir = new Vector2(dir.y, -dir.x); // pointing down-right

            // Outline pass
            DrawThickSegment(buf, s, bow.x + dir.x * 10f, bow.y + dir.y * 10f, tip.x, tip.y, 7.2f, outline);
            // Collar near bow
            Vector2 collar = bow + dir * 21f;
            DrawThickSegment(buf, s, collar.x - toothDir.x * 9f, collar.y - toothDir.y * 9f,
                collar.x + toothDir.x * 9f, collar.y + toothDir.y * 9f, 4.5f, outline);
            // Teeth outline
            Vector2 t1 = tip - dir * 13f;
            Vector2 t2 = tip - dir * 2f;
            DrawThickSegment(buf, s, t1.x, t1.y, t1.x + toothDir.x * 13f, t1.y + toothDir.y * 13f, 5.2f, outline);
            DrawThickSegment(buf, s, t2.x, t2.y, t2.x + toothDir.x * 17f, t2.y + toothDir.y * 17f, 5.2f, outline);

            // Bow outline
            FillCircle(buf, s, bow.x, bow.y, 20f, outline);

            // Gold fill pass
            DrawThickSegment(buf, s, bow.x + dir.x * 10f, bow.y + dir.y * 10f, tip.x, tip.y, 4.4f, gold);
            DrawThickSegment(buf, s, bow.x + dir.x * 12f - toothDir.x * 1.4f, bow.y + dir.y * 12f - toothDir.y * 1.4f,
                tip.x - toothDir.x * 1.4f, tip.y - toothDir.y * 1.4f, 1.4f, goldHi);
            DrawThickSegment(buf, s, collar.x - toothDir.x * 7f, collar.y - toothDir.y * 7f,
                collar.x + toothDir.x * 7f, collar.y + toothDir.y * 7f, 2.5f, goldShade);

            DrawThickSegment(buf, s, t1.x, t1.y, t1.x + toothDir.x * 11f, t1.y + toothDir.y * 11f, 2.8f, gold);
            DrawThickSegment(buf, s, t2.x, t2.y, t2.x + toothDir.x * 15f, t2.y + toothDir.y * 15f, 2.8f, gold);

            // Gold bow ring with hole cutout (clear center)
            FillRing(buf, s, bow.x, bow.y, 17f, 8f, gold);
            FillRing(buf, s, bow.x, bow.y, 14.5f, 11.5f, goldHi);
            // Re-punch inner hole outline & transparent cutout with anti-aliased inner edge
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), bow);
                    if (d < 8.4f && d >= 6.7f)
                        BlendOverBuf(buf, s, x, y, new Color(outline.r, outline.g, outline.b, outline.a * Mathf.Clamp01(8.4f - d)));
                    else if (d < 6.7f)
                    {
                        float holeAlpha = Mathf.Clamp01((d - 5.7f) / 1.0f);
                        buf[y * s + x] = new Color(outline.r, outline.g, outline.b, outline.a * holeAlpha);
                    }
                }
            }

            // Little diamond sparkle on bow
            FillFourPointStar(buf, s, 18f, 44f, 6f, Color.white);
        }

        private static void DrawBillete(Color[] buf, int s)
        {
            FillRadialGlow(buf, s, 48f, 48f, 44f, new Color(0.28f, 0.92f, 0.42f, 0.20f));

            Color outline = new Color(0.06f, 0.20f, 0.10f, 1f);
            Color stackEdge = new Color(0.14f, 0.46f, 0.22f, 1f);
            Color greenMain = new Color(0.22f, 0.72f, 0.34f, 1f);
            Color greenLight = new Color(0.55f, 0.90f, 0.55f, 1f);
            Color band = new Color(0.95f, 0.86f, 0.45f, 1f);
            Color bandShade = new Color(0.76f, 0.62f, 0.20f, 1f);

            // Back bill slightly offset
            FillRotatedRoundedRect(buf, s, 52f, 54f, 66f, 38f, 5f, -0.14f, outline);
            FillRotatedRoundedRect(buf, s, 52f, 54f, 61f, 33f, 3.5f, -0.14f, stackEdge);

            // Thickness layers of bundle
            FillRotatedRoundedRect(buf, s, 46f, 40f, 68f, 38f, 5f, 0.08f, outline);
            FillRotatedRoundedRect(buf, s, 46f, 43f, 68f, 38f, 5f, 0.08f, outline);
            FillRotatedRoundedRect(buf, s, 46f, 43f, 63f, 33f, 3.5f, 0.08f, stackEdge);

            // Top crisp bill
            FillRotatedRoundedRect(buf, s, 46f, 47f, 68f, 39f, 5f, 0.08f, outline);
            FillRotatedRoundedRect(buf, s, 46f, 47f, 63f, 34f, 3.5f, 0.08f, greenMain);
            // Inner decorative frame
            FillRotatedRoundedRect(buf, s, 46f, 47f, 55f, 26f, 2f, 0.08f, greenLight);
            FillRotatedRoundedRect(buf, s, 46f, 47f, 51f, 22f, 1.5f, 0.08f, greenMain);

            // Center gold wrap band
            FillRotatedRoundedRect(buf, s, 46f, 47f, 22f, 40f, 2f, 0.08f, outline);
            FillRotatedRoundedRect(buf, s, 46f, 47f, 18f, 36f, 1.5f, 0.08f, band);
            FillRotatedRoundedRect(buf, s, 46f, 40f, 18f, 7f, 1f, 0.08f, bandShade);

            // Bold '$' drawn cleanly in center
            DrawDollarSign(buf, s, 46f, 47f, outline, new Color(0.10f, 0.42f, 0.18f, 1f));
            DrawDollarSign(buf, s, 46f, 48.2f, Color.clear, new Color(1f, 0.99f, 0.90f, 1f));
        }

        private static void DrawSevenCroto(Color[] buf, int s)
        {
            // Radiant golden-crimson jackpot aura
            FillRadialGlow(buf, s, 48f, 48f, 48f, new Color(1f, 0.68f, 0.12f, 0.42f));
            FillRadialGlow(buf, s, 48f, 48f, 30f, new Color(1f, 0.22f, 0.18f, 0.35f));

            Color outline = new Color(0.22f, 0.04f, 0.04f, 1f);
            Color sideFill = new Color(0.96f, 0.64f, 0.10f, 1f);
            Color mainFillTop = new Color(1f, 0.93f, 0.34f, 1f);
            Color mainFillBot = new Color(0.92f, 0.14f, 0.14f, 1f);

            // Left & right 7s slightly smaller and golden
            DrawStylizedSeven(buf, s, 21f, 44f, 22f, 36f, outline, sideFill, new Color(0.82f, 0.20f, 0.10f, 1f));
            DrawStylizedSeven(buf, s, 75f, 44f, 22f, 36f, outline, sideFill, new Color(0.82f, 0.20f, 0.10f, 1f));

            // Center hero 7 larger with glowing gold-to-crimson gradient
            DrawStylizedSeven(buf, s, 48f, 50f, 32f, 54f, outline, mainFillTop, mainFillBot);

            // Arcade jackpot sparkles
            FillFourPointStar(buf, s, 18f, 78f, 8f, new Color(1f, 0.96f, 0.65f, 1f));
            FillFourPointStar(buf, s, 78f, 76f, 7f, Color.white);
            FillFourPointStar(buf, s, 50f, 86f, 6f, new Color(1f, 0.85f, 0.30f, 1f));
        }

        private static void DrawStylizedSeven(Color[] buf, int s, float cx, float cy, float w, float h, Color outline, Color fillTop, Color fillBot)
        {
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;
            float topY = cy + halfH;
            float botY = cy - halfH;
            float thick = w * 0.29f;

            // Outline pass
            DrawThickSegment(buf, s, cx - halfW, topY - thick * 0.35f, cx + halfW, topY - thick * 0.35f, thick * 0.72f + 3.2f, outline);
            DrawThickSegment(buf, s, cx + halfW - thick * 0.45f, topY - thick * 0.2f, cx - halfW * 0.18f, botY + thick * 0.2f, thick * 0.68f + 3.2f, outline);

            // Fill pass with gradient
            for (int y = Mathf.Max(0, Mathf.FloorToInt(botY - 6f)); y < Mathf.Min(s, Mathf.CeilToInt(topY + 6f)); y++)
            {
                float ty = Mathf.Clamp01((y - botY) / h);
                Color grad = Color.Lerp(fillBot, fillTop, ty);
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - halfW - 6f)); x < Mathf.Min(s, Mathf.CeilToInt(cx + halfW + 6f)); x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float dTop = DistToSegment(p, new Vector2(cx - halfW, topY - thick * 0.35f), new Vector2(cx + halfW, topY - thick * 0.35f));
                    float dDiag = DistToSegment(p, new Vector2(cx + halfW - thick * 0.45f, topY - thick * 0.2f), new Vector2(cx - halfW * 0.18f, botY + thick * 0.2f));
                    float d = Mathf.Min(dTop - thick * 0.52f, dDiag - thick * 0.48f);
                    if (d < 0.8f)
                    {
                        Color c = grad;
                        // Top specular bevel
                        if (ty > 0.80f && d < -0.5f) c = Color.Lerp(c, Color.white, 0.55f);
                        c.a = Mathf.Clamp01(0.8f - d);
                        BlendOverBuf(buf, s, x, y, c);
                    }
                }
            }
        }

        private static void DrawDollarSign(Color[] buf, int s, float cx, float cy, Color outline, Color fill)
        {
            if (outline.a > 0f)
            {
                DrawThickSegment(buf, s, cx, cy - 11f, cx, cy + 11f, 3.0f, outline);
                DrawThickSegment(buf, s, cx + 4.5f, cy + 6.5f, cx - 4.5f, cy + 6.5f, 2.8f, outline);
                DrawThickSegment(buf, s, cx - 4.5f, cy + 6.5f, cx - 4.5f, cy + 0.5f, 2.8f, outline);
                DrawThickSegment(buf, s, cx - 4.5f, cy + 0.5f, cx + 4.5f, cy + 0.5f, 2.8f, outline);
                DrawThickSegment(buf, s, cx + 4.5f, cy + 0.5f, cx + 4.5f, cy - 6.0f, 2.8f, outline);
                DrawThickSegment(buf, s, cx + 4.5f, cy - 6.0f, cx - 4.5f, cy - 6.0f, 2.8f, outline);
            }

            DrawThickSegment(buf, s, cx, cy - 10f, cx, cy + 10f, 1.3f, fill);
            DrawThickSegment(buf, s, cx + 4.2f, cy + 6.2f, cx - 4.2f, cy + 6.2f, 1.6f, fill);
            DrawThickSegment(buf, s, cx - 4.2f, cy + 6.2f, cx - 4.2f, cy + 0.5f, 1.6f, fill);
            DrawThickSegment(buf, s, cx - 4.2f, cy + 0.5f, cx + 4.2f, cy + 0.5f, 1.6f, fill);
            DrawThickSegment(buf, s, cx + 4.2f, cy + 0.5f, cx + 4.2f, cy - 5.8f, 1.6f, fill);
            DrawThickSegment(buf, s, cx + 4.2f, cy - 5.8f, cx - 4.2f, cy - 5.8f, 1.6f, fill);
        }

        // -----------------------------------------------------------------
        // Primitivas gráficas anti-aliased
        // -----------------------------------------------------------------

        private static float SdRoundedBox(float px, float py, float bx, float by, float r)
        {
            float dx = Mathf.Abs(px) - bx + r;
            float dy = Mathf.Abs(py) - by + r;
            float outD = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
            float inD = Mathf.Min(Mathf.Max(dx, dy), 0f);
            return outD + inD - r;
        }

        private static float SdHeart(float x, float y)
        {
            x = Mathf.Abs(x);
            if (y + x > 1.0f)
                return Vector2.Distance(new Vector2(x, y), new Vector2(0.25f, 0.75f)) - Mathf.Sqrt(2f) * 0.25f;
            float d1 = (x * x + (y - 1.0f) * (y - 1.0f));
            float t = Mathf.Max(x + y, 0f) * 0.5f;
            float d2 = (x - t) * (x - t) + (y - t) * (y - t);
            return Mathf.Sqrt(Mathf.Min(d1, d2)) * Mathf.Sign(x - y);
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = Vector2.Dot(ab, ab);
            if (lenSq < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static void FillCircle(Color[] buf, int s, float cx, float cy, float radius, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 2f));
            int x1 = Mathf.Min(s - 1, Mathf.CeilToInt(cx + radius + 2f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 2f));
            int y1 = Mathf.Min(s - 1, Mathf.CeilToInt(cy + radius + 2f));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f) * col.a;
                    if (a > 0f) BlendOverBuf(buf, s, x, y, new Color(col.r, col.g, col.b, a));
                }
            }
        }

        private static void FillRing(Color[] buf, int s, float cx, float cy, float outerR, float innerR, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - outerR - 2f));
            int x1 = Mathf.Min(s - 1, Mathf.CeilToInt(cx + outerR + 2f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - outerR - 2f));
            int y1 = Mathf.Min(s - 1, Mathf.CeilToInt(cy + outerR + 2f));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float aOut = Mathf.Clamp01(outerR - d + 0.5f);
                    float aIn = Mathf.Clamp01(d - innerR + 0.5f);
                    float a = aOut * aIn * col.a;
                    if (a > 0f) BlendOverBuf(buf, s, x, y, new Color(col.r, col.g, col.b, a));
                }
            }
        }

        private static void FillEllipse(Color[] buf, int s, float cx, float cy, float rx, float ry, Color col)
        {
            FillRotatedEllipse(buf, s, cx, cy, rx, ry, 0f, col, 0f);
        }

        private static void FillRotatedEllipse(Color[] buf, int s, float cx, float cy, float rx, float ry, float angleRad, Color col, float extra)
        {
            float maxR = Mathf.Max(rx, ry) + extra + 2f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - maxR));
            int x1 = Mathf.Min(s - 1, Mathf.CeilToInt(cx + maxR));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - maxR));
            int y1 = Mathf.Min(s - 1, Mathf.CeilToInt(cy + maxR));
            float c = Mathf.Cos(-angleRad);
            float sn = Mathf.Sin(-angleRad);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float lx = dx * c - dy * sn;
                    float ly = dx * sn + dy * c;
                    float d = Mathf.Sqrt((lx / rx) * (lx / rx) + (ly / ry) * (ly / ry));
                    float a = Mathf.Clamp01((1f - d) * Mathf.Min(rx, ry) + 0.5f) * col.a;
                    if (a > 0f) BlendOverBuf(buf, s, x, y, new Color(col.r, col.g, col.b, a));
                }
            }
        }

        private static void FillRoundedRect(Color[] buf, int s, float cx, float cy, float w, float h, float r, Color col)
        {
            FillRotatedRoundedRect(buf, s, cx, cy, w, h, r, 0f, col);
        }

        private static void FillRotatedRoundedRect(Color[] buf, int s, float cx, float cy, float w, float h, float r, float angleRad, Color col)
        {
            float half = Mathf.Sqrt(w * w + h * h) * 0.5f + 2f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - half));
            int x1 = Mathf.Min(s - 1, Mathf.CeilToInt(cx + half));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - half));
            int y1 = Mathf.Min(s - 1, Mathf.CeilToInt(cy + half));
            float c = Mathf.Cos(-angleRad);
            float sn = Mathf.Sin(-angleRad);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float lx = dx * c - dy * sn;
                    float ly = dx * sn + dy * c;
                    float d = SdRoundedBox(lx, ly, w * 0.5f, h * 0.5f, r);
                    float a = Mathf.Clamp01(0.5f - d) * col.a;
                    if (a > 0f) BlendOverBuf(buf, s, x, y, new Color(col.r, col.g, col.b, a));
                }
            }
        }

        private static void DrawThickSegment(Color[] buf, int s, float x1, float y1, float x2, float y2, float radius, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x1, x2) - radius - 2f));
            int xmax = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(x1, x2) + radius + 2f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y1, y2) - radius - 2f));
            int ymax = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(y1, y2) + radius + 2f));
            Vector2 a = new Vector2(x1, y1);
            Vector2 b = new Vector2(x2, y2);
            for (int y = y0; y <= ymax; y++)
            {
                for (int x = x0; x <= xmax; x++)
                {
                    float d = DistToSegment(new Vector2(x, y), a, b);
                    float alpha = Mathf.Clamp01(radius - d + 0.5f) * col.a;
                    if (alpha > 0f) BlendOverBuf(buf, s, x, y, new Color(col.r, col.g, col.b, alpha));
                }
            }
        }

        private static void FillRadialGlow(Color[] buf, int s, float cx, float cy, float radius, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius));
            int x1 = Mathf.Min(s - 1, Mathf.CeilToInt(cx + radius));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius));
            int y1 = Mathf.Min(s - 1, Mathf.CeilToInt(cy + radius));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / radius;
                    if (d < 1f)
                    {
                        float a = Mathf.Pow(1f - d, 1.8f) * col.a;
                        BlendOverBuf(buf, s, x, y, new Color(col.r, col.g, col.b, a));
                    }
                }
            }
        }

        private static void FillFourPointStar(Color[] buf, int s, float cx, float cy, float r, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1f));
            int x1 = Mathf.Min(s - 1, Mathf.CeilToInt(cx + r + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1f));
            int y1 = Mathf.Min(s - 1, Mathf.CeilToInt(cy + r + 1f));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float ax = Mathf.Abs(x - cx) / r;
                    float ay = Mathf.Abs(y - cy) / r;
                    float d = Mathf.Pow(ax, 0.55f) + Mathf.Pow(ay, 0.55f);
                    float a = Mathf.Clamp01((1f - d) * 3.5f) * col.a;
                    if (a > 0f) BlendOverBuf(buf, s, x, y, new Color(col.r, col.g, col.b, a));
                }
            }
        }

        private static void BlendOverBuf(Color[] buf, int s, int x, int y, Color src)
        {
            if (x < 0 || x >= s || y < 0 || y >= s || src.a <= 0f) return;
            int idx = y * s + x;
            buf[idx] = BlendOver(buf[idx], src);
        }

        private static Color BlendOver(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 1e-5f) return Color.clear;
            float r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA;
            float g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA;
            float b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA;
            return new Color(r, g, b, outA);
        }

        private static Sprite CreateSprite(Color[] buf, int w, int h, string name, Vector4 border = default)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = buf[i];
            tex.SetPixels32(px);
            tex.Apply(false, false);
            var sprite = border == Vector4.zero
                ? Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f)
                : Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = name;
            return sprite;
        }
    }
}
