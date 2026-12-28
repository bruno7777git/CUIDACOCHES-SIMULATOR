using System;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Cheats;

namespace Cuidacoches.UI
{
    public class GodModePanelUI : MonoBehaviour
    {
        [SerializeField] private GodModeController controller;
        [SerializeField] private RectTransform pausePanelRoot;
        [SerializeField] private Font uiFont;

        private bool _built;
        private bool _subscribed;
        private Text _masterLabel;
        private Text _entryLabel;
        private Text _titleLabel;
        private Text _timeLabel;
        private Text _weatherLabel;
        private Text _eventLabel;
        private Button _timeMorningButton;
        private Button _timeAfternoonButton;
        private Button _timeNightButton;
        private Button _weatherClearButton;
        private Button _weatherHeatButton;
        private Button _weatherColdButton;
        private Button _weatherRainButton;
        private Button _weatherSnowButton;
        private Button _eventNightclubButton;
        private Button _eventMatchDayButton;
        private Button _eventConcertButton;
        private Button _eventRobberyButton;
        private Button _eventRaidButton;
        private Button _giveEverythingButton;
        private Button _giveLevelMaxButton;
        private Button _conquerZonesButton;
        private LocaleService _boundLocale;

        public Button EntryButton { get; private set; }
        public Button GodModeToggleButton { get; private set; }
        public GameObject GodPanel { get; private set; }

        private void Start()
        {
            if (controller == null) controller = FindAnyObjectByType<GodModeController>();
            if (pausePanelRoot == null)
            {
                var found = GameObject.Find("PausePanel");
                if (found != null) pausePanelRoot = found.GetComponent<RectTransform>();
            }
            Subscribe();
            BindLocale();
            BuildUi();
        }

        private void OnEnable()
        {
            Subscribe();
            BindLocale();
        }

        private void OnDisable()
        {
            Unsubscribe();
            UnbindLocale();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            UnbindLocale();
        }

        public void Configure(GodModeController godController, RectTransform pauseRoot, Font font)
        {
            controller = godController;
            pausePanelRoot = pauseRoot;
            if (font != null) uiFont = font;
            Subscribe();
            BindLocale();
            BuildUi();
        }

        private void Subscribe()
        {
            if (_subscribed || controller == null) return;
            _subscribed = true;
            controller.OnGodModeChanged += HandleGodModeChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || controller == null) return;
            _subscribed = false;
            controller.OnGodModeChanged -= HandleGodModeChanged;
        }

        private void BindLocale()
        {
            var target = CoreServices.LocaleService;
            if (ReferenceEquals(_boundLocale, target)) return;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = target;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void UnbindLocale()
        {
            if (_boundLocale == null) return;
            _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = null;
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshLocalizedTexts();
            RefreshVisibility(controller != null && controller.IsEnabled);
        }

        private void HandleGodModeChanged(bool enabled)
        {
            RefreshVisibility(enabled);
        }

        private void RefreshVisibility(bool enabled)
        {
            if (GodPanel != null) GodPanel.SetActive(enabled);
            if (_masterLabel != null)
            {
                _masterLabel.text = Loc(enabled ? "godmode_on" : "godmode_off", enabled ? "MODO DIOS: ON" : "MODO DIOS: OFF");
            }
        }

        public void BuildUi()
        {
            if (_built) return;
            if (pausePanelRoot == null) return;
            _built = true;
            BindLocale();

            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var center = new Vector2(0.5f, 0.5f);
            var centerTop = new Vector2(0.5f, 1f);

            EntryButton = CreateButton(
                pausePanelRoot,
                "GodModeEntryButton",
                Loc("godmode_entry", "MODO DIOS"),
                center, center, center,
                new Vector2(0f, -226f),
                new Vector2(200f, 38f),
                font,
                () => controller?.ToggleGodMode());
            _entryLabel = EntryButton != null ? EntryButton.GetComponentInChildren<Text>() : null;

            var panelGo = new GameObject("GodModePanel", typeof(RectTransform));
            panelGo.transform.SetParent(pausePanelRoot, false);
            var panelImage = panelGo.AddComponent<Image>();
            panelImage.sprite = ProceduralUiSprites.GetRoundedRect(20);
            panelImage.type = Image.Type.Sliced;
            panelImage.color = new Color(0.08f, 0.09f, 0.13f, 0.96f);
            var panelShadow = panelGo.AddComponent<Shadow>();
            panelShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            panelShadow.effectDistance = new Vector2(0f, -8f);
            var panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 0.5f);
            panelRt.anchorMax = new Vector2(1f, 0.5f);
            panelRt.pivot = new Vector2(1f, 0.5f);
            panelRt.anchoredPosition = new Vector2(-30f, 0f);
            panelRt.sizeDelta = new Vector2(560f, 470f);
            GodPanel = panelGo;

            _titleLabel = CreateText(panelGo.transform, "GodTitle", Loc("godmode_title", "MODO DIOS"), centerTop, centerTop, centerTop, new Vector2(0f, -10f), new Vector2(400f, 30f), 24, font, new Color(1f, 0.85f, 0.25f));

            GodModeToggleButton = CreateButton(
                panelGo.transform,
                "GodMasterButton",
                Loc("godmode_on", "MODO DIOS: ON"),
                centerTop, centerTop, centerTop,
                new Vector2(0f, -46f),
                new Vector2(260f, 34f),
                font,
                () => controller?.ToggleGodMode());
            _masterLabel = GodModeToggleButton.GetComponentInChildren<Text>();

            _timeLabel = CreateText(panelGo.transform, "TimeLabel", Loc("godmode_time", "HORA"), centerTop, centerTop, centerTop, new Vector2(0f, -88f), new Vector2(200f, 22f), 15, font, new Color(0.85f, 0.9f, 0.95f));
            _timeMorningButton = CreateButton(panelGo.transform, "GodTimeMorning", Loc("time_morning", "Mañana"), centerTop, centerTop, centerTop, new Vector2(-160f, -112f), new Vector2(150f, 30f), font, () => { if (controller != null) controller.SetTimeBlock(TimeBlock.Morning); });
            _timeAfternoonButton = CreateButton(panelGo.transform, "GodTimeAfternoon", Loc("time_afternoon", "Tarde"), centerTop, centerTop, centerTop, new Vector2(0f, -112f), new Vector2(150f, 30f), font, () => { if (controller != null) controller.SetTimeBlock(TimeBlock.Afternoon); });
            _timeNightButton = CreateButton(panelGo.transform, "GodTimeNight", Loc("time_night", "Noche"), centerTop, centerTop, centerTop, new Vector2(160f, -112f), new Vector2(150f, 30f), font, () => { if (controller != null) controller.SetTimeBlock(TimeBlock.Night); });

            _weatherLabel = CreateText(panelGo.transform, "WeatherLabel", Loc("godmode_weather", "CLIMA"), centerTop, centerTop, centerTop, new Vector2(0f, -150f), new Vector2(200f, 22f), 15, font, new Color(0.85f, 0.9f, 0.95f));
            _weatherClearButton = CreateButton(panelGo.transform, "GodWeatherClear", Loc("weather_clear", "Despejado"), centerTop, centerTop, centerTop, new Vector2(-200f, -174f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Clear); }, 11);
            _weatherHeatButton = CreateButton(panelGo.transform, "GodWeatherHeat", Loc("weather_heatwave", "Calor extremo"), centerTop, centerTop, centerTop, new Vector2(-100f, -174f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Heatwave); }, 11);
            _weatherColdButton = CreateButton(panelGo.transform, "GodWeatherCold", Loc("weather_cold", "Frío"), centerTop, centerTop, centerTop, new Vector2(0f, -174f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Cold); }, 11);
            _weatherRainButton = CreateButton(panelGo.transform, "GodWeatherRain", Loc("weather_rain", "Lluvia"), centerTop, centerTop, centerTop, new Vector2(100f, -174f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Rain); }, 11);
            _weatherSnowButton = CreateButton(panelGo.transform, "GodWeatherSnow", Loc("weather_snow", "Nieve"), centerTop, centerTop, centerTop, new Vector2(200f, -174f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Snow); }, 11);

            _eventLabel = CreateText(panelGo.transform, "EventLabel", Loc("godmode_events", "EVENTOS"), centerTop, centerTop, centerTop, new Vector2(0f, -212f), new Vector2(200f, 22f), 15, font, new Color(0.85f, 0.9f, 0.95f));
            _eventNightclubButton = CreateButton(panelGo.transform, "GodEventNightclub", Loc("event_nightclub", "Noche de boliche"), centerTop, centerTop, centerTop, new Vector2(-200f, -236f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_nightclub"); }, 11);
            _eventMatchDayButton = CreateButton(panelGo.transform, "GodEventMatchDay", Loc("event_match_day", "Día de partido"), centerTop, centerTop, centerTop, new Vector2(-100f, -236f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_match_day"); }, 11);
            _eventConcertButton = CreateButton(panelGo.transform, "GodEventConcert", Loc("event_concert", "Recital"), centerTop, centerTop, centerTop, new Vector2(0f, -236f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_concert"); }, 11);
            _eventRobberyButton = CreateButton(panelGo.transform, "GodEventRobbery", Loc("event_store_robbery", "Robo en tienda"), centerTop, centerTop, centerTop, new Vector2(100f, -236f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_store_robbery"); }, 11);
            _eventRaidButton = CreateButton(panelGo.transform, "GodEventRaid", Loc("event_police_raid", "Redada policial"), centerTop, centerTop, centerTop, new Vector2(200f, -236f), new Vector2(96f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_police_raid"); }, 11);

            _giveEverythingButton = CreateButton(panelGo.transform, "GodGiveEverything", Loc("godmode_give_all", "Darme todo"), centerTop, centerTop, centerTop, new Vector2(-115f, -286f), new Vector2(220f, 34f), font, () => { if (controller != null) controller.GiveEverything(); });
            _giveLevelMaxButton = CreateButton(panelGo.transform, "GodGiveLevelMax", Loc("godmode_level_max", "Nivel 20"), centerTop, centerTop, centerTop, new Vector2(115f, -286f), new Vector2(220f, 34f), font, () => { if (controller != null) controller.GiveLevelMax(); });
            _conquerZonesButton = CreateButton(panelGo.transform, "GodConquerZones", Loc("godmode_conquer_zones", "Conquistar Cuadras 2 y 3"), centerTop, centerTop, centerTop, new Vector2(0f, -330f), new Vector2(440f, 34f), font, () => { if (controller != null) controller.ConquerAllZones(); });

            RefreshLocalizedTexts();
            RefreshVisibility(controller != null && controller.IsEnabled);
        }

        private void RefreshLocalizedTexts()
        {
            SetText(_entryLabel, "godmode_entry", "MODO DIOS");
            SetText(_titleLabel, "godmode_title", "MODO DIOS");
            SetText(_timeLabel, "godmode_time", "HORA");
            SetText(_weatherLabel, "godmode_weather", "CLIMA");
            SetText(_eventLabel, "godmode_events", "EVENTOS");
            SetButtonText(_timeMorningButton, "time_morning", "Mañana");
            SetButtonText(_timeAfternoonButton, "time_afternoon", "Tarde");
            SetButtonText(_timeNightButton, "time_night", "Noche");
            SetButtonText(_weatherClearButton, "weather_clear", "Despejado");
            SetButtonText(_weatherHeatButton, "weather_heatwave", "Calor extremo");
            SetButtonText(_weatherColdButton, "weather_cold", "Frío");
            SetButtonText(_weatherRainButton, "weather_rain", "Lluvia");
            SetButtonText(_weatherSnowButton, "weather_snow", "Nieve");
            SetButtonText(_eventNightclubButton, "event_nightclub", "Noche de boliche");
            SetButtonText(_eventMatchDayButton, "event_match_day", "Día de partido");
            SetButtonText(_eventConcertButton, "event_concert", "Recital");
            SetButtonText(_eventRobberyButton, "event_store_robbery", "Robo en tienda");
            SetButtonText(_eventRaidButton, "event_police_raid", "Redada policial");
            SetButtonText(_giveEverythingButton, "godmode_give_all", "Darme todo");
            SetButtonText(_giveLevelMaxButton, "godmode_level_max", "Nivel 20");
            SetButtonText(_conquerZonesButton, "godmode_conquer_zones", "Conquistar Cuadras 2 y 3");
            SetButtonText(GodModeToggleButton, controller != null && controller.IsEnabled ? "godmode_on" : "godmode_off", controller != null && controller.IsEnabled ? "MODO DIOS: ON" : "MODO DIOS: OFF");
        }

        private static void SetText(Text text, string key, string fallback)
        {
            if (text != null) text.text = Loc(key, fallback);
        }

        private static void SetButtonText(Button button, string key, string fallback)
        {
            if (button == null) return;
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null) text.text = Loc(key, fallback);
        }

        private static string Loc(string key, string fallback)
        {
            var locale = CoreServices.LocaleService;
            if (locale == null) return fallback;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? fallback : value;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Font font,
            Action onClick,
            int fontSize = 14)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var image = go.AddComponent<Image>();
            image.sprite = ProceduralUiSprites.GetRoundedRect(10);
            image.type = Image.Type.Sliced;
            image.color = new Color(0.18f, 0.2f, 0.28f, 0.95f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(4f, 0f);
            trt.offsetMax = new Vector2(-4f, 0f);
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;

            if (onClick != null) button.onClick.AddListener(() => onClick());
            return button;
        }

        private static Text CreateText(
            Transform parent,
            string name,
            string content,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            int fontSize,
            Font font,
            Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
    }
}
