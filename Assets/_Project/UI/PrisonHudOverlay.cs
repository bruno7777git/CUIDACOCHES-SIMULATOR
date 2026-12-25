using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Localization;
using Cuidacoches.Gameplay.Prison;

namespace Cuidacoches.UI
{
    /// <summary>Indicador compacto de carcel: tiempo restante, fianza y alambre de fuga.</summary>
    public class PrisonHudOverlay : MonoBehaviour
    {
        [SerializeField] private Font uiFont;
        private RectTransform _panelRoot;
        private Text _text;
        private bool _built;

        private void Awake()
        {
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var panelGo = new GameObject("PrisonHudPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            var rt = panelGo.GetComponent<RectTransform>();
            _panelRoot = rt;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(620f, 42f);
            var bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.07f, 0.10f, 0.88f);

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.layer = gameObject.layer;
            textGo.transform.SetParent(panelGo.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 4f);
            trt.offsetMax = new Vector2(-8f, -4f);
            _text = textGo.AddComponent<Text>();
            _text.font = font;
            _text.fontSize = 15;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.color = new Color(1f, 0.86f, 0.25f);
            _text.raycastTarget = false;
        }

        private void Update()
        {
            EnsureBuilt();
            var handler = PrisonSceneJailHandler.ActiveInstance;
            if (handler == null || handler.Session == null)
            {
                if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
                if (_text != null) _text.text = string.Empty;
                return;
            }
            if (_panelRoot != null && !_panelRoot.gameObject.activeSelf) _panelRoot.gameObject.SetActive(true);
            var session = handler.Session;
            session.Tick(Time.deltaTime);
            LocaleService locale = CoreServices.LocaleService;
            string pattern = locale != null ? locale.GetString("UI_Strings", "prison_hud_line") : "[UI_Strings:prison_hud_line]";
            string toolYes = locale != null ? locale.GetString("UI_Strings", "prison_tool_yes") : "SI";
            string toolNo = locale != null ? locale.GetString("UI_Strings", "prison_tool_no") : "NO";
            string tool = session.HasEscapeTool ? toolYes : toolNo;
            try
            {
                _text.text = string.Format(pattern, Mathf.CeilToInt(session.RemainingSentenceSeconds), session.BailCost, tool);
            }
            catch
            {
                _text.text = "CARCEL " + Mathf.CeilToInt(session.RemainingSentenceSeconds) + "s $" + session.BailCost;
            }
        }
    }
}
