using System;
using UnityEngine;
using UnityEngine.UI;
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

        public Button EntryButton { get; private set; }
        public Button GodModeToggleButton { get; private set; }
        public GameObject GodPanel { get; private set; }

        private void Start()
        {
            if (controller == null) controller = FindFirstObjectByType<GodModeController>();
            if (pausePanelRoot == null)
            {
                var found = GameObject.Find("PausePanel");
                if (found != null) pausePanelRoot = found.GetComponent<RectTransform>();
            }
            Subscribe();
            BuildUi();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        public void Configure(GodModeController godController, RectTransform pauseRoot, Font font)
        {
            controller = godController;
            pausePanelRoot = pauseRoot;
            if (font != null) uiFont = font;
            Subscribe();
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

        private void HandleGodModeChanged(bool enabled)
        {
            RefreshVisibility(enabled);
        }

        private void RefreshVisibility(bool enabled)
        {
            if (GodPanel != null) GodPanel.SetActive(enabled);
            if (_masterLabel != null) _masterLabel.text = enabled ? "MODO DIOS: ON" : "MODO DIOS: OFF";
        }

        public void BuildUi()
        {
            if (_built) return;
            _built = true;
            if (pausePanelRoot == null) return;

            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var centerTop = new Vector2(0.5f, 1f);

            EntryButton = CreateButton(
                pausePanelRoot,
                "GodModeEntryButton",
                "MODO DIOS",
                topLeft, topLeft, topLeft,
                new Vector2(20f, -20f),
                new Vector2(180f, 40f),
                font,
                () => controller?.ToggleGodMode());

            var panelGo = new GameObject("GodModePanel", typeof(RectTransform));
            panelGo.transform.SetParent(pausePanelRoot, false);
            var panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0.08f, 0.09f, 0.13f, 0.96f);
            var panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 0.5f);
            panelRt.anchorMax = new Vector2(1f, 0.5f);
            panelRt.pivot = new Vector2(1f, 0.5f);
            panelRt.anchoredPosition = new Vector2(-30f, 0f);
            panelRt.sizeDelta = new Vector2(700f, 470f);
            GodPanel = panelGo;

            CreateText(panelGo.transform, "GodTitle", "MODO DIOS", centerTop, centerTop, centerTop, new Vector2(0f, -10f), new Vector2(400f, 30f), 24, font, new Color(1f, 0.85f, 0.25f));

            GodModeToggleButton = CreateButton(
                panelGo.transform,
                "GodMasterButton",
                "MODO DIOS: ON",
                centerTop, centerTop, centerTop,
                new Vector2(0f, -46f),
                new Vector2(260f, 34f),
                font,
                () => controller?.ToggleGodMode());
            _masterLabel = GodModeToggleButton.GetComponentInChildren<Text>();

            CreateText(panelGo.transform, "TimeLabel", "HORA", centerTop, centerTop, centerTop, new Vector2(0f, -88f), new Vector2(200f, 22f), 15, font, new Color(0.85f, 0.9f, 0.95f));
            CreateButton(panelGo.transform, "GodTimeMorning", "Mañana", centerTop, centerTop, centerTop, new Vector2(-200f, -112f), new Vector2(150f, 30f), font, () => { if (controller != null) controller.SetTimeBlock(TimeBlock.Morning); });
            CreateButton(panelGo.transform, "GodTimeAfternoon", "Tarde", centerTop, centerTop, centerTop, new Vector2(0f, -112f), new Vector2(150f, 30f), font, () => { if (controller != null) controller.SetTimeBlock(TimeBlock.Afternoon); });
            CreateButton(panelGo.transform, "GodTimeNight", "Noche", centerTop, centerTop, centerTop, new Vector2(200f, -112f), new Vector2(150f, 30f), font, () => { if (controller != null) controller.SetTimeBlock(TimeBlock.Night); });

            CreateText(panelGo.transform, "WeatherLabel", "CLIMA", centerTop, centerTop, centerTop, new Vector2(0f, -150f), new Vector2(200f, 22f), 15, font, new Color(0.85f, 0.9f, 0.95f));
            CreateButton(panelGo.transform, "GodWeatherClear", "Despejado", centerTop, centerTop, centerTop, new Vector2(-260f, -174f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Clear); });
            CreateButton(panelGo.transform, "GodWeatherHeat", "Calor", centerTop, centerTop, centerTop, new Vector2(-130f, -174f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Heatwave); });
            CreateButton(panelGo.transform, "GodWeatherCold", "Frío", centerTop, centerTop, centerTop, new Vector2(0f, -174f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Cold); });
            CreateButton(panelGo.transform, "GodWeatherRain", "Lluvia", centerTop, centerTop, centerTop, new Vector2(130f, -174f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Rain); });
            CreateButton(panelGo.transform, "GodWeatherSnow", "Nieve", centerTop, centerTop, centerTop, new Vector2(260f, -174f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.SetWeather(WeatherType.Snow); });

            CreateText(panelGo.transform, "EventLabel", "EVENTOS", centerTop, centerTop, centerTop, new Vector2(0f, -212f), new Vector2(200f, 22f), 15, font, new Color(0.85f, 0.9f, 0.95f));
            CreateButton(panelGo.transform, "GodEventNightclub", "Boliche", centerTop, centerTop, centerTop, new Vector2(-260f, -236f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_nightclub"); });
            CreateButton(panelGo.transform, "GodEventMatchDay", "Partido", centerTop, centerTop, centerTop, new Vector2(-130f, -236f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_match_day"); });
            CreateButton(panelGo.transform, "GodEventConcert", "Recital", centerTop, centerTop, centerTop, new Vector2(0f, -236f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_concert"); });
            CreateButton(panelGo.transform, "GodEventRobbery", "Robo", centerTop, centerTop, centerTop, new Vector2(130f, -236f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_store_robbery"); });
            CreateButton(panelGo.transform, "GodEventRaid", "Redada", centerTop, centerTop, centerTop, new Vector2(260f, -236f), new Vector2(126f, 30f), font, () => { if (controller != null) controller.TriggerEvent("event_police_raid"); });

            CreateButton(panelGo.transform, "GodGiveEverything", "Darme todo", centerTop, centerTop, centerTop, new Vector2(-180f, -286f), new Vector2(200f, 34f), font, () => { if (controller != null) controller.GiveEverything(); });
            CreateButton(panelGo.transform, "GodGiveLevelMax", "Nivel 20", centerTop, centerTop, centerTop, new Vector2(40f, -286f), new Vector2(200f, 34f), font, () => { if (controller != null) controller.GiveLevelMax(); });
            CreateButton(panelGo.transform, "GodConquerZones", "Conquistar Cuadras 2 y 3", centerTop, centerTop, centerTop, new Vector2(-70f, -330f), new Vector2(420f, 34f), font, () => { if (controller != null) controller.ConquerAllZones(); });

            RefreshVisibility(controller != null && controller.IsEnabled);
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
            Action onClick)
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
            image.color = new Color(0.18f, 0.2f, 0.28f, 0.95f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = 14;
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
