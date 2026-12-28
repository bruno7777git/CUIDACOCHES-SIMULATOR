using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Gameplay.Crime;

namespace Cuidacoches.UI
{
    /// <summary>HUD compacto y estilizado del minijuego de ganzua: pines, intentos, barra redondeada y flash de feedback.</summary>
    public class LockpickHudUI : MonoBehaviour
    {
        private const float FlashDuration = 0.25f;
        private const float LookupIntervalSeconds = 0.5f;

        private static readonly Color PanelBaseColor = new Color(0.07f, 0.08f, 0.11f, 0.94f);
        private static readonly Color PanelBorderBaseColor = new Color(0.88f, 0.66f, 0.18f, 0.72f);
        private static readonly Color TrackColor = new Color(0.14f, 0.16f, 0.21f, 1f);
        private static readonly Color GreenZoneColor = new Color(0.20f, 0.85f, 0.42f, 0.92f);
        private static readonly Color PointerBaseColor = new Color(1f, 0.96f, 0.82f, 1f);
        private static readonly Color PointerGoldOutline = new Color(1f, 0.78f, 0.22f, 0.95f);
        private static readonly Color FlashHitColor = new Color(0.20f, 0.92f, 0.45f, 0.95f);
        private static readonly Color FlashMissColor = new Color(0.95f, 0.25f, 0.22f, 0.95f);
        private static readonly Color AmberTextColor = new Color(1f, 0.82f, 0.28f, 1f);
        private static readonly Color MutedTextColor = new Color(0.76f, 0.80f, 0.86f, 0.90f);
        private static readonly Color AttemptActiveColor = new Color(0.96f, 0.36f, 0.32f, 1f);
        private static readonly Color AttemptSpentColor = new Color(0.24f, 0.26f, 0.32f, 0.85f);

        [SerializeField] private SimpleLockpickMinigame minigame;
        [SerializeField] private Font uiFont;

        private SimpleLockpickMinigame _subscribedMinigame;
        private RectTransform _panel;
        private Image _panelBorder;
        private Image _panelBg;
        private Text _titleLabel;
        private Text _pinLabel;
        private Text _attemptsLabel;
        private Text _controlsLabel;
        private Image[] _attemptDots;
        private RectTransform _greenZone;
        private RectTransform _pointer;
        private Image _pointerImg;
        private float _flashTimer;
        private Color _flashColor;
        private float _nextLookupTime;
        private bool _built;

        public void Configure(SimpleLockpickMinigame game)
        {
            minigame = game;
            SyncSubscription(ResolveActiveMinigame());
        }

        private void Awake()
        {
            EnsureBuilt();
            if (_panel != null) _panel.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private SimpleLockpickMinigame ResolveActiveMinigame()
        {
            var active = SimpleLockpickMinigame.ActiveInstance;
            if (active != null && active.IsActive) return active;

            if (minigame == null && Time.unscaledTime >= _nextLookupTime)
            {
                _nextLookupTime = Time.unscaledTime + LookupIntervalSeconds;
                minigame = FindAnyObjectByType<SimpleLockpickMinigame>();
            }
            return minigame;
        }

        private void SyncSubscription(SimpleLockpickMinigame target)
        {
            if (_subscribedMinigame == target) return;
            Unsubscribe();
            _subscribedMinigame = target;
            if (_subscribedMinigame != null)
            {
                _subscribedMinigame.OnStrikeResolved += HandleStrikeResolved;
                _subscribedMinigame.OnCancelled += HandleCancelled;
            }
        }

        private void Unsubscribe()
        {
            if (_subscribedMinigame != null)
            {
                _subscribedMinigame.OnStrikeResolved -= HandleStrikeResolved;
                _subscribedMinigame.OnCancelled -= HandleCancelled;
                _subscribedMinigame = null;
            }
        }

        private void HandleCancelled()
        {
            _flashTimer = 0f;
        }

        private void HandleStrikeResolved(LockpickStrikeResult result)
        {
            if (result.Success)
            {
                _flashColor = FlashHitColor;
                _flashTimer = FlashDuration;
            }
            else if (result.Missed)
            {
                _flashColor = FlashMissColor;
                _flashTimer = FlashDuration;
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite roundedPanel = ProceduralUiSprites.GetRoundedRect(14);
            Sprite roundedTrack = ProceduralUiSprites.GetRoundedRect(8);
            Sprite roundedPill = ProceduralUiSprites.GetRoundedRect(6);
            Sprite circle = ProceduralUiSprites.GetCircle();

            // Outer border frame (flashes green/red on strike)
            var borderGo = new GameObject("LockpickPanel", typeof(RectTransform));
            borderGo.layer = gameObject.layer;
            borderGo.transform.SetParent(transform, false);
            _panel = borderGo.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0.5f, 0f);
            _panel.anchorMax = new Vector2(0.5f, 0f);
            _panel.pivot = new Vector2(0.5f, 0f);
            _panel.anchoredPosition = new Vector2(0f, 148f);
            _panel.sizeDelta = new Vector2(456f, 112f);
            _panelBorder = borderGo.AddComponent<Image>();
            _panelBorder.sprite = roundedPanel;
            _panelBorder.type = Image.Type.Sliced;
            _panelBorder.color = PanelBorderBaseColor;

            // Inner dark background
            var innerGo = new GameObject("InnerBg", typeof(RectTransform));
            innerGo.layer = gameObject.layer;
            innerGo.transform.SetParent(borderGo.transform, false);
            var innerRt = innerGo.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(2f, 2f);
            innerRt.offsetMax = new Vector2(-2f, -2f);
            _panelBg = innerGo.AddComponent<Image>();
            _panelBg.sprite = ProceduralUiSprites.GetRoundedRect(12);
            _panelBg.type = Image.Type.Sliced;
            _panelBg.color = PanelBaseColor;

            // Header row with disjoint anchor bands to prevent overlap
            var headerGo = new GameObject("Header", typeof(RectTransform));
            headerGo.layer = gameObject.layer;
            headerGo.transform.SetParent(innerGo.transform, false);
            var headerRt = headerGo.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = new Vector2(0f, -8f);
            headerRt.sizeDelta = new Vector2(0f, 24f);

            // Header left: GANZUA title [0.04..0.34]
            var titleGo = new GameObject("Title", typeof(RectTransform));
            titleGo.layer = gameObject.layer;
            titleGo.transform.SetParent(headerGo.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.04f, 0f);
            titleRt.anchorMax = new Vector2(0.34f, 1f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            var title = titleGo.AddComponent<Text>();
            title.font = font;
            title.fontSize = 15;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleLeft;
            title.color = AmberTextColor;
            title.text = Loc("lockpick_title", "GANZÚA");
            _titleLabel = title;

            // Header center: Pin counter [0.35..0.65]
            var pinGo = new GameObject("PinCounter", typeof(RectTransform));
            pinGo.layer = gameObject.layer;
            pinGo.transform.SetParent(headerGo.transform, false);
            var pinRt = pinGo.GetComponent<RectTransform>();
            pinRt.anchorMin = new Vector2(0.35f, 0f);
            pinRt.anchorMax = new Vector2(0.65f, 1f);
            pinRt.offsetMin = Vector2.zero;
            pinRt.offsetMax = Vector2.zero;
            _pinLabel = pinGo.AddComponent<Text>();
            _pinLabel.font = font;
            _pinLabel.fontSize = 13;
            _pinLabel.fontStyle = FontStyle.Bold;
            _pinLabel.alignment = TextAnchor.MiddleCenter;
            _pinLabel.color = Color.white;
            _pinLabel.text = Format(Loc("lockpick_pin", "Pin {0}/{1}"), 1, 2);

            // Header right: Attempts label + circular dots [0.66..0.96]
            var attemptsGo = new GameObject("AttemptsGroup", typeof(RectTransform));
            attemptsGo.layer = gameObject.layer;
            attemptsGo.transform.SetParent(headerGo.transform, false);
            var attemptsRt = attemptsGo.GetComponent<RectTransform>();
            attemptsRt.anchorMin = new Vector2(0.66f, 0f);
            attemptsRt.anchorMax = new Vector2(0.96f, 1f);
            attemptsRt.offsetMin = Vector2.zero;
            attemptsRt.offsetMax = Vector2.zero;

            var attTextGo = new GameObject("Label", typeof(RectTransform));
            attTextGo.layer = gameObject.layer;
            attTextGo.transform.SetParent(attemptsGo.transform, false);
            var attTextRt = attTextGo.GetComponent<RectTransform>();
            attTextRt.anchorMin = Vector2.zero;
            attTextRt.anchorMax = Vector2.one;
            attTextRt.offsetMin = Vector2.zero;
            attTextRt.offsetMax = new Vector2(-38f, 0f);
            var attText = attTextGo.AddComponent<Text>();
            attText.font = font;
            attText.fontSize = 11;
            attText.alignment = TextAnchor.MiddleRight;
            attText.color = MutedTextColor;
            attText.text = Loc("lockpick_attempts", "Intentos");
            _attemptsLabel = attText;

            _attemptDots = new Image[LockpickMinigameLogic.MaxFailures];
            for (int i = 0; i < _attemptDots.Length; i++)
            {
                var dotGo = new GameObject($"AttemptDot_{i}", typeof(RectTransform));
                dotGo.layer = gameObject.layer;
                dotGo.transform.SetParent(attemptsGo.transform, false);
                var dotRt = dotGo.GetComponent<RectTransform>();
                dotRt.anchorMin = new Vector2(1f, 0.5f);
                dotRt.anchorMax = new Vector2(1f, 0.5f);
                dotRt.pivot = new Vector2(1f, 0.5f);
                dotRt.anchoredPosition = new Vector2(-((_attemptDots.Length - 1 - i) * 16f), 0f);
                dotRt.sizeDelta = new Vector2(12f, 12f);
                var dotImg = dotGo.AddComponent<Image>();
                dotImg.sprite = circle;
                dotImg.color = AttemptActiveColor;
                _attemptDots[i] = dotImg;
            }

            // Rounded bar track
            var trackGo = new GameObject("Track", typeof(RectTransform));
            trackGo.layer = gameObject.layer;
            trackGo.transform.SetParent(innerGo.transform, false);
            var track = trackGo.GetComponent<RectTransform>();
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.pivot = new Vector2(0.5f, 0.5f);
            track.anchoredPosition = new Vector2(0f, -2f);
            track.sizeDelta = new Vector2(-32f, 24f);
            var trackImg = trackGo.AddComponent<Image>();
            trackImg.sprite = roundedTrack;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = TrackColor;

            // Green sweet-spot zone
            var greenGo = new GameObject("GreenZone", typeof(RectTransform));
            greenGo.layer = gameObject.layer;
            greenGo.transform.SetParent(trackGo.transform, false);
            _greenZone = greenGo.GetComponent<RectTransform>();
            _greenZone.anchorMin = new Vector2(0.34f, 0f);
            _greenZone.anchorMax = new Vector2(0.66f, 1f);
            _greenZone.offsetMin = new Vector2(0f, 2f);
            _greenZone.offsetMax = new Vector2(0f, -2f);
            var greenImg = greenGo.AddComponent<Image>();
            greenImg.sprite = roundedPill;
            greenImg.type = Image.Type.Sliced;
            greenImg.color = GreenZoneColor;

            // Subtle center guide line inside green zone
            var centerMarkGo = new GameObject("CenterMark", typeof(RectTransform));
            centerMarkGo.layer = gameObject.layer;
            centerMarkGo.transform.SetParent(greenGo.transform, false);
            var cmRt = centerMarkGo.GetComponent<RectTransform>();
            cmRt.anchorMin = new Vector2(0.5f, 0f);
            cmRt.anchorMax = new Vector2(0.5f, 1f);
            cmRt.offsetMin = new Vector2(-1f, 2f);
            cmRt.offsetMax = new Vector2(1f, -2f);
            var cmImg = centerMarkGo.AddComponent<Image>();
            cmImg.color = new Color(1f, 1f, 1f, 0.55f);

            // White/gold bouncing pointer
            var pointerGo = new GameObject("Pointer", typeof(RectTransform));
            pointerGo.layer = gameObject.layer;
            pointerGo.transform.SetParent(trackGo.transform, false);
            _pointer = pointerGo.GetComponent<RectTransform>();
            _pointer.anchorMin = new Vector2(0f, 0f);
            _pointer.anchorMax = new Vector2(0f, 1f);
            _pointer.offsetMin = new Vector2(-4f, -3f);
            _pointer.offsetMax = new Vector2(4f, 3f);
            var pointerGlow = pointerGo.AddComponent<Image>();
            pointerGlow.sprite = roundedPill;
            pointerGlow.type = Image.Type.Sliced;
            pointerGlow.color = PointerGoldOutline;

            var pointerCoreGo = new GameObject("PointerCore", typeof(RectTransform));
            pointerCoreGo.layer = gameObject.layer;
            pointerCoreGo.transform.SetParent(pointerGo.transform, false);
            var coreRt = pointerCoreGo.GetComponent<RectTransform>();
            coreRt.anchorMin = Vector2.zero;
            coreRt.anchorMax = Vector2.one;
            coreRt.offsetMin = new Vector2(2f, 2f);
            coreRt.offsetMax = new Vector2(-2f, -2f);
            _pointerImg = pointerCoreGo.AddComponent<Image>();
            _pointerImg.color = PointerBaseColor;

            // Footer controls hint
            var hintGo = new GameObject("ControlsHint", typeof(RectTransform));
            hintGo.layer = gameObject.layer;
            hintGo.transform.SetParent(innerGo.transform, false);
            var hintRt = hintGo.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(0.5f, 0f);
            hintRt.anchoredPosition = new Vector2(0f, 8f);
            hintRt.sizeDelta = new Vector2(-24f, 20f);
            var hintText = hintGo.AddComponent<Text>();
            hintText.font = font;
            hintText.fontSize = 11;
            hintText.alignment = TextAnchor.MiddleCenter;
            hintText.color = MutedTextColor;
            hintText.text = Loc("lockpick_controls", "LMB / Espacio: Clavar · RMB / Esc: Salir");
            _controlsLabel = hintText;
        }

        private void Update()
        {
            var currentMinigame = ResolveActiveMinigame();
            SyncSubscription(currentMinigame);

            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - Time.unscaledDeltaTime);
            }

            bool active = currentMinigame != null && currentMinigame.IsActive && currentMinigame.Logic != null;
            bool showPanel = active || _flashTimer > 0f;
            if (_panel != null && _panel.gameObject.activeSelf != showPanel)
            {
                _panel.gameObject.SetActive(showPanel);
            }
            if (!showPanel) return;

            EnsureBuilt();
            RefreshLocalizedLabels();
            ApplyFlashColors();
            if (!active) return;

            var logic = currentMinigame.Logic;
            int currentPin = Mathf.Min(logic.PinsCompleted + 1, logic.PinsRequired);
            _pinLabel.text = Format(Loc("lockpick_pin", "Pin {0}/{1}"), currentPin, logic.PinsRequired);

            int remaining = logic.AttemptsRemaining;
            for (int i = 0; i < _attemptDots.Length; i++)
            {
                _attemptDots[i].color = i < remaining ? AttemptActiveColor : AttemptSpentColor;
            }

            float left = Mathf.Clamp01(logic.GreenZoneCenter01 - logic.GreenZoneWidth01 * 0.5f);
            float right = Mathf.Clamp01(logic.GreenZoneCenter01 + logic.GreenZoneWidth01 * 0.5f);
            _greenZone.anchorMin = new Vector2(left, 0f);
            _greenZone.anchorMax = new Vector2(right, 1f);

            float p = Mathf.Clamp01(logic.Pointer01);
            _pointer.anchorMin = new Vector2(p, 0f);
            _pointer.anchorMax = new Vector2(p, 1f);
            _pointer.offsetMin = new Vector2(-4f, -3f);
            _pointer.offsetMax = new Vector2(4f, 3f);
        }

        private void RefreshLocalizedLabels()
        {
            if (_titleLabel != null) _titleLabel.text = Loc("lockpick_title", "GANZÚA");
            if (_attemptsLabel != null) _attemptsLabel.text = Loc("lockpick_attempts", "Intentos");
            if (_controlsLabel != null) _controlsLabel.text = Loc("lockpick_controls", "LMB / Espacio: Clavar · RMB / Esc: Salir");
        }

        private static string Loc(string key, string fallback)
        {
            var locale = CoreServices.LocaleService;
            if (locale == null) return fallback;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? fallback : value;
        }

        private static string Format(string pattern, params object[] args)
        {
            try
            {
                return string.Format(pattern, args);
            }
            catch
            {
                return pattern;
            }
        }

        private void ApplyFlashColors()
        {
            if (_flashTimer > 0f)
            {
                float t = _flashTimer / FlashDuration;
                _panelBorder.color = Color.Lerp(PanelBorderBaseColor, _flashColor, t);
                _panelBg.color = Color.Lerp(PanelBaseColor, new Color(_flashColor.r * 0.25f, _flashColor.g * 0.25f, _flashColor.b * 0.25f, 0.95f), t);
                _pointerImg.color = Color.Lerp(PointerBaseColor, _flashColor, t * 0.7f);
            }
            else
            {
                _panelBorder.color = PanelBorderBaseColor;
                _panelBg.color = PanelBaseColor;
                _pointerImg.color = PointerBaseColor;
            }
        }
    }
}
