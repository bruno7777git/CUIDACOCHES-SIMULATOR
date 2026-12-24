using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Gameplay.Crime;

namespace Cuidacoches.UI
{
    /// <summary>Barra compacta del minijuego de ganzua: zona verde y puntero rebotando.</summary>
    public class LockpickHudUI : MonoBehaviour
    {
        [SerializeField] private SimpleLockpickMinigame minigame;
        [SerializeField] private Font uiFont;
        private RectTransform _panel;
        private RectTransform _greenZone;
        private RectTransform _pointer;
        private bool _built;

        public void Configure(SimpleLockpickMinigame game)
        {
            minigame = game;
        }

        private void Awake()
        {
            EnsureBuilt();
            if (_panel != null) _panel.gameObject.SetActive(false);
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var panelGo = new GameObject("LockpickPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            _panel = panelGo.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0.5f, 0f);
            _panel.anchorMax = new Vector2(0.5f, 0f);
            _panel.pivot = new Vector2(0.5f, 0f);
            _panel.anchoredPosition = new Vector2(0f, 150f);
            _panel.sizeDelta = new Vector2(420f, 74f);
            var bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.08f, 0.11f, 0.92f);

            var titleGo = new GameObject("Title", typeof(RectTransform));
            titleGo.layer = gameObject.layer;
            titleGo.transform.SetParent(panelGo.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -6f);
            titleRt.sizeDelta = new Vector2(-20f, 24f);
            var title = titleGo.AddComponent<Text>();
            title.font = font;
            title.fontSize = 14;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = new Color(1f, 0.85f, 0.25f);
            title.text = "Ganzua - LMB / Espacio";

            var trackGo = new GameObject("Track", typeof(RectTransform));
            trackGo.layer = gameObject.layer;
            trackGo.transform.SetParent(panelGo.transform, false);
            var track = trackGo.GetComponent<RectTransform>();
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0.5f, 0f);
            track.anchoredPosition = new Vector2(0f, 16f);
            track.sizeDelta = new Vector2(-30f, 20f);
            var trackImg = trackGo.AddComponent<Image>();
            trackImg.color = new Color(0.18f, 0.20f, 0.24f, 1f);

            var greenGo = new GameObject("GreenZone", typeof(RectTransform));
            greenGo.layer = gameObject.layer;
            greenGo.transform.SetParent(trackGo.transform, false);
            _greenZone = greenGo.GetComponent<RectTransform>();
            _greenZone.anchorMin = new Vector2(0.34f, 0f);
            _greenZone.anchorMax = new Vector2(0.66f, 1f);
            _greenZone.offsetMin = Vector2.zero;
            _greenZone.offsetMax = Vector2.zero;
            var greenImg = greenGo.AddComponent<Image>();
            greenImg.color = new Color(0.20f, 0.85f, 0.35f, 0.9f);

            var pointerGo = new GameObject("Pointer", typeof(RectTransform));
            pointerGo.layer = gameObject.layer;
            pointerGo.transform.SetParent(trackGo.transform, false);
            _pointer = pointerGo.GetComponent<RectTransform>();
            _pointer.anchorMin = new Vector2(0f, 0f);
            _pointer.anchorMax = new Vector2(0f, 1f);
            _pointer.offsetMin = new Vector2(-2f, 0f);
            _pointer.offsetMax = new Vector2(2f, 0f);
            var pointerImg = pointerGo.AddComponent<Image>();
            pointerImg.color = new Color(1f, 0.88f, 0.25f, 1f);
        }

        private void Update()
        {
            if (minigame == null) minigame = FindFirstObjectByType<SimpleLockpickMinigame>();
            bool active = minigame != null && minigame.IsActive && minigame.Logic != null;
            if (_panel != null && _panel.gameObject.activeSelf != active) _panel.gameObject.SetActive(active);
            if (!active) return;
            EnsureBuilt();
            var logic = minigame.Logic;
            float left = Mathf.Clamp01(logic.GreenZoneCenter01 - logic.GreenZoneWidth01 * 0.5f);
            float right = Mathf.Clamp01(logic.GreenZoneCenter01 + logic.GreenZoneWidth01 * 0.5f);
            _greenZone.anchorMin = new Vector2(left, 0f);
            _greenZone.anchorMax = new Vector2(right, 1f);

            float p = Mathf.Clamp01(logic.Pointer01);
            _pointer.anchorMin = new Vector2(p, 0f);
            _pointer.anchorMax = new Vector2(p, 1f);
            _pointer.offsetMin = new Vector2(-2f, 0f);
            _pointer.offsetMax = new Vector2(2f, 0f);
        }
    }
}
