using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Menú de pausa estilizado dentro de PausePanel: Continuar, Guardar partida,
    /// Cambiar idioma (ES/EN), Nueva partida (con confirmación) y Guardar y Salir.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private RectTransform pausePanelRoot;
        [SerializeField] private Font uiFont;

        private const string LookSensitivityPrefKey = "cc_look_sensitivity";
        private const string InvertYPrefKey = "cc_invert_y";
        private static readonly float[] LookSensitivities = { 0.08f, 0.12f, 0.18f };

        private bool _built;
        private bool _subscribed;
        private bool _confirmingNewGame;
        private bool _timeFrozen;
        private Text _titleText;
        private Text _statusText;
        private Text _resumeLabel;
        private Text _saveLabel;
        private Text _langLabel;
        private Text _sensitivityLabel;
        private Text _invertYLabel;
        private Text _newGameLabel;
        private Text _quitLabel;

        public bool IsBuilt => _built;
        public Text StatusText => _statusText;

        private void Awake()
        {
            ResolvePausePanel();
            BuildUi();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            RestoreTimeScale();
            Unsubscribe();
        }

        private void OnDestroy()
        {
            RestoreTimeScale();
        }

        public void Configure(RectTransform root, Font font = null)
        {
            pausePanelRoot = root;
            if (font != null) uiFont = font;
            BuildUi();
            RefreshLabels();
        }

        private void ResolvePausePanel()
        {
            if (pausePanelRoot != null) return;
            var found = transform.Find("PausePanel");
            if (found != null) pausePanelRoot = found.GetComponent<RectTransform>();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<PauseToggledEvent>(HandlePauseToggled);
            if (CoreServices.LocaleService != null)
            {
                CoreServices.LocaleService.OnLocaleChanged += HandleLocaleChanged;
            }
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PauseToggledEvent>(HandlePauseToggled);
            if (CoreServices.LocaleService != null)
            {
                CoreServices.LocaleService.OnLocaleChanged -= HandleLocaleChanged;
            }
        }

        private void HandlePauseToggled(PauseToggledEvent evt)
        {
            _confirmingNewGame = false;
            if (evt.IsPaused)
            {
                FreezeTime();
                BuildUi();
                if (_statusText != null) _statusText.text = string.Empty;
                RefreshLabels();
            }
            else
            {
                RestoreTimeScale();
            }
        }

        private void FreezeTime()
        {
            _timeFrozen = true;
            Time.timeScale = 0f;
        }

        private void RestoreTimeScale()
        {
            if (!_timeFrozen) return;
            _timeFrozen = false;
            Time.timeScale = 1f;
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshLabels();
        }

        public void BuildUi()
        {
            if (_built) return;
            ResolvePausePanel();
            if (pausePanelRoot == null) return;
            _built = true;

            // Hide legacy standalone LanguageToggleButton if present so the menu is unified
            var legacyLang = pausePanelRoot.Find("LanguageToggleButton");
            if (legacyLang != null) legacyLang.gameObject.SetActive(false);

            // Ensure dark backdrop on PausePanel
            var backdrop = pausePanelRoot.GetComponent<Image>();
            if (backdrop == null) backdrop = pausePanelRoot.gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.06f, 0.78f);

            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var cardGo = new GameObject("PauseCard", typeof(RectTransform));
            cardGo.layer = pausePanelRoot.gameObject.layer;
            cardGo.transform.SetParent(pausePanelRoot, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(360f, 520f);

            var cardBg = cardGo.AddComponent<Image>();
            cardBg.sprite = ProceduralUiSprites.GetWetCardboardSprite();
            cardBg.type = Image.Type.Sliced;
            cardBg.color = new Color(0.26f, 0.21f, 0.15f, 0.98f);
            var shadow = cardGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(0f, -8f);

            // Diagonal electrical tape strips holding the pause cardboard
            var tapeL = new GameObject("PauseTapeL", typeof(RectTransform));
            tapeL.transform.SetParent(cardGo.transform, false);
            var tlRt = tapeL.GetComponent<RectTransform>();
            tlRt.anchorMin = new Vector2(0f, 1f); tlRt.anchorMax = new Vector2(0f, 1f);
            tlRt.anchoredPosition = new Vector2(18f, -8f); tlRt.sizeDelta = new Vector2(82f, 22f);
            tlRt.localRotation = Quaternion.Euler(0f, 0f, 30f);
            var tlImg = tapeL.AddComponent<Image>(); tlImg.sprite = ProceduralUiSprites.GetDuctTapeSprite(); tlImg.color = new Color(0.11f, 0.12f, 0.15f, 0.94f); tlImg.raycastTarget = false;

            var tapeR = new GameObject("PauseTapeR", typeof(RectTransform));
            tapeR.transform.SetParent(cardGo.transform, false);
            var trRt = tapeR.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 1f); trRt.anchorMax = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-18f, -8f); trRt.sizeDelta = new Vector2(82f, 22f);
            trRt.localRotation = Quaternion.Euler(0f, 0f, -30f);
            var trImg = tapeR.AddComponent<Image>(); trImg.sprite = ProceduralUiSprites.GetDuctTapeSprite(); trImg.color = new Color(0.11f, 0.12f, 0.15f, 0.94f); trImg.raycastTarget = false;

            _titleText = CreateText(cardGo.transform, "PauseTitle", "PAUSA", new Vector2(0f, 222f), new Vector2(320f, 36f), 24, font, new Color(1f, 0.86f, 0.28f), FontStyle.Bold);

            _resumeLabel = CreateMenuButton(cardGo.transform, "BtnResume", "Continuar", new Vector2(0f, 160f), font, new Color(0.18f, 0.48f, 0.28f, 0.96f), OnResumeClicked);
            _saveLabel = CreateMenuButton(cardGo.transform, "BtnSave", "Guardar partida", new Vector2(0f, 104f), font, new Color(0.18f, 0.24f, 0.36f, 0.96f), OnSaveClicked);
            _langLabel = CreateMenuButton(cardGo.transform, "BtnLanguage", "Idioma: Español", new Vector2(0f, 48f), font, new Color(0.18f, 0.24f, 0.36f, 0.96f), OnLanguageClicked);
            _sensitivityLabel = CreateMenuButton(cardGo.transform, "BtnSensitivity", "Sensibilidad: 0.12", new Vector2(0f, -8f), font, new Color(0.18f, 0.24f, 0.36f, 0.96f), OnSensitivityClicked);
            _invertYLabel = CreateMenuButton(cardGo.transform, "BtnInvertY", "Invertir eje Y: No", new Vector2(0f, -64f), font, new Color(0.18f, 0.24f, 0.36f, 0.96f), OnInvertYClicked);
            _newGameLabel = CreateMenuButton(cardGo.transform, "BtnNewGame", "Nueva partida", new Vector2(0f, -120f), font, new Color(0.36f, 0.22f, 0.14f, 0.96f), OnNewGameClicked);
            _quitLabel = CreateMenuButton(cardGo.transform, "BtnQuit", "Guardar y salir", new Vector2(0f, -176f), font, new Color(0.46f, 0.16f, 0.16f, 0.96f), OnQuitClicked);

            _statusText = CreateText(cardGo.transform, "PauseStatus", string.Empty, new Vector2(0f, -222f), new Vector2(330f, 24f), 13, font, new Color(0.45f, 0.95f, 0.58f), FontStyle.Normal);
            RefreshLabels();
        }

        public void OnResumeClicked()
        {
            _confirmingNewGame = false;
            RestoreTimeScale();
            var fps = FindAnyObjectByType<FirstPersonController>();
            if (fps != null) fps.ResumeFromPause();
            else EventBus.Publish(new PauseToggledEvent(false));
        }

        public void OnSaveClicked()
        {
            _confirmingNewGame = false;
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            bool ok = bootstrap != null && bootstrap.SaveCurrentState();
            bool isEn = IsEnglish();
            SetStatus(
                ok ? (isEn ? "Game saved!" : "¡Partida guardada!") : (isEn ? "Could not save." : "No se pudo guardar."),
                ok ? new Color(0.45f, 0.95f, 0.58f) : new Color(1f, 0.45f, 0.4f));
        }

        public void OnLanguageClicked()
        {
            _confirmingNewGame = false;
            var hud = FindAnyObjectByType<MinimalHudController>();
            if (hud != null)
            {
                hud.ToggleLanguage();
            }
            else if (CoreServices.LocaleService != null)
            {
                string next = CoreServices.LocaleService.CurrentLocaleCode == "es" ? "en" : "es";
                CoreServices.LocaleService.SetLocale(next);
            }
            RefreshLabels();
        }

        public void OnSensitivityClicked()
        {
            _confirmingNewGame = false;
            float current = PlayerPrefs.GetFloat(LookSensitivityPrefKey, 0.12f);
            int currentIndex = 1;
            float bestDelta = float.MaxValue;
            for (int i = 0; i < LookSensitivities.Length; i++)
            {
                float delta = Mathf.Abs(LookSensitivities[i] - current);
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    currentIndex = i;
                }
            }
            float next = LookSensitivities[(currentIndex + 1) % LookSensitivities.Length];
            PlayerPrefs.SetFloat(LookSensitivityPrefKey, next);
            PlayerPrefs.Save();
            RefreshLabels();
        }

        public void OnInvertYClicked()
        {
            _confirmingNewGame = false;
            int current = PlayerPrefs.GetInt(InvertYPrefKey, 0);
            PlayerPrefs.SetInt(InvertYPrefKey, current != 0 ? 0 : 1);
            PlayerPrefs.Save();
            RefreshLabels();
        }

        public void OnNewGameClicked()
        {
            bool isEn = IsEnglish();
            if (!_confirmingNewGame)
            {
                _confirmingNewGame = true;
                SetStatus(isEn ? "Click again to erase save & restart" : "Clic de nuevo para borrar save y reiniciar", new Color(1f, 0.78f, 0.3f));
                RefreshLabels();
                return;
            }

            _confirmingNewGame = false;
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            if (bootstrap != null && bootstrap.SaveManager != null)
            {
                bootstrap.SaveManager.DeleteSave();
            }
            // Limpiar estáticos de sesión y restaurar el reloj antes de recargar para caer en el selector de rasgo.
            Cuidacoches.Gameplay.Progression.StartingTraitApplier.ResetForNewGame();
            Cuidacoches.Gameplay.World.ZoneAcquisitionService.Shared.ClearPurchasedZones();
            MainMenuOverlayUI.ResetSessionState();
            RestoreTimeScale();
            if (Application.isPlaying)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        public void OnQuitClicked()
        {
            _confirmingNewGame = false;
            bool isEn = IsEnglish();
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            bool ok = bootstrap != null && bootstrap.SaveCurrentState();
            if (!ok)
            {
                SetStatus(isEn ? "Could not save." : "No se pudo guardar.", new Color(1f, 0.45f, 0.4f));
                return;
            }
            RestoreTimeScale();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshLabels()
        {
            bool isEn = IsEnglish();
            if (_titleText != null) _titleText.text = isEn ? "PAUSED" : "PAUSA";
            if (_resumeLabel != null) _resumeLabel.text = isEn ? "Resume" : "Continuar";
            if (_saveLabel != null) _saveLabel.text = isEn ? "Save Game" : "Guardar partida";
            if (_langLabel != null) _langLabel.text = isEn ? "Language: English" : "Idioma: Español";
            if (_sensitivityLabel != null)
            {
                float sensitivity = PlayerPrefs.GetFloat(LookSensitivityPrefKey, 0.12f);
                string value = sensitivity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                _sensitivityLabel.text = isEn ? $"Sensitivity: {value}" : $"Sensibilidad: {value}";
            }
            if (_invertYLabel != null)
            {
                bool invert = PlayerPrefs.GetInt(InvertYPrefKey, 0) != 0;
                _invertYLabel.text = isEn
                    ? $"Invert Y axis: {(invert ? "Yes" : "No")}"
                    : $"Invertir eje Y: {(invert ? "Sí" : "No")}";
            }
            if (_newGameLabel != null)
            {
                _newGameLabel.text = _confirmingNewGame
                    ? (isEn ? "Confirm New Game?" : "¿Confirmar nueva partida?")
                    : (isEn ? "New Game" : "Nueva partida");
            }
            if (_quitLabel != null) _quitLabel.text = isEn ? "Save & Quit" : "Guardar y salir";
        }

        private void SetStatus(string message, Color color)
        {
            if (_statusText == null) return;
            _statusText.text = message;
            _statusText.color = color;
        }

        private static bool IsEnglish()
        {
            LocaleService locale = CoreServices.LocaleService;
            return locale != null && locale.CurrentLocaleCode == "en";
        }

        private static Text CreateMenuButton(Transform parent, string name, string label, Vector2 anchoredPos, Font font, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(280f, 44f);

            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetRoundedRect(10);
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(bgColor, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(bgColor, Color.black, 0.20f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);

            var text = CreateText(go.transform, "Label", label, Vector2.zero, new Vector2(260f, 36f), 15, font, Color.white, FontStyle.Bold);
            return text;
        }

        private static Text CreateText(Transform parent, string name, string content, Vector2 anchoredPos, Vector2 size, int fontSize, Font font, Color color, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
    }
}
