using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Menú Principal diegético con estética Croto / Villero Estilizado sobre la vista del barrio:
    /// Continuar partida (si existe save), Nueva partida con selector de Rasgo Inicial, Idioma y Salir.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class MainMenuOverlayUI : MonoBehaviour
    {
        private static bool _sessionStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _sessionStarted = false;
        }

        [SerializeField] private bool showOnPlayStart = true;
        [SerializeField] private Font uiFont;

        private RectTransform _root;
        private GameObject _mainView;
        private GameObject _traitView;
        private Button _continueBtn;
        private Text _continueLabel;
        private Text _titleText;
        private Text _subtitleText;
        private Text _newGameLabel;
        private Text _langLabel;
        private Text _quitLabel;
        private Text _traitHeaderText;
        private Text _startTraitBtnLabel;
        private Text _backTraitBtnLabel;
        private readonly Image[] _traitCardBgs = new Image[4];

        private StartingTraitId _selectedTrait = StartingTraitId.None;
        private bool _built;
        private bool _isOpen;
        private FirstPersonController _fps;

        public bool IsOpen => _isOpen;
        public StartingTraitId SelectedTrait => _selectedTrait;

        public static void ResetSessionFlagForTest() => _sessionStarted = false;

        private void Start()
        {
            if (showOnPlayStart && Application.isPlaying && !_sessionStarted)
            {
                OpenMainMenu();
            }
        }

        public void OpenMainMenu()
        {
            EnsureBuilt();
            _isOpen = true;
            if (_root != null) _root.gameObject.SetActive(true);
            ShowMainView();

            if (Application.isPlaying)
            {
                if (_fps == null) _fps = FindAnyObjectByType<FirstPersonController>();
                if (_fps != null)
                {
                    _fps.SetMovementLocked(true);
                    _fps.SetPauseSuppressed(true);
                }
            }
            RefreshLabels();
        }

        public void CloseMainMenu()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _sessionStarted = true;
            if (_root != null) _root.gameObject.SetActive(false);
            if (_fps != null)
            {
                _fps.SetPauseSuppressed(false);
                _fps.SetMovementLocked(false);
            }
        }

        public void SelectTrait(StartingTraitId trait)
        {
            _selectedTrait = trait;
            RefreshTraitHighlights();
        }

        public void OnContinueClicked()
        {
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            if (bootstrap != null)
            {
                bootstrap.LoadCurrentState();
            }
            CloseMainMenu();
        }

        public void OnOpenNewGameTraits()
        {
            EnsureBuilt();
            if (_mainView != null) _mainView.SetActive(false);
            if (_traitView != null) _traitView.SetActive(true);
            RefreshTraitHighlights();
        }

        public void OnStartNewGameConfirmed()
        {
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            if (bootstrap != null)
            {
                bootstrap.StartNewGameWithTrait(_selectedTrait);
            }
            CloseMainMenu();
        }

        public void OnToggleLanguage()
        {
            var hud = FindAnyObjectByType<MinimalHudController>();
            if (hud != null) hud.ToggleLanguage();
            else if (CoreServices.LocaleService != null)
            {
                string next = CoreServices.LocaleService.CurrentLocaleCode == "es" ? "en" : "es";
                CoreServices.LocaleService.SetLocale(next);
            }
            RefreshLabels();
        }

        public void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ShowMainView()
        {
            if (_mainView != null) _mainView.SetActive(true);
            if (_traitView != null) _traitView.SetActive(false);
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var rootGo = new GameObject("MainMenuOverlay", typeof(RectTransform));
            rootGo.layer = gameObject.layer;
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.SetAsLastSibling();
            _root = rootGo.GetComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            rootGo.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.06f, 0.80f);

            // Central Croto Wet-Cardboard Card
            var card = new GameObject("MainMenuCard", typeof(RectTransform));
            card.layer = rootGo.layer;
            card.transform.SetParent(rootGo.transform, false);
            var cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(460f, 470f);
            var cardImg = card.AddComponent<Image>();
            cardImg.sprite = ProceduralUiSprites.GetWetCardboardSprite();
            cardImg.type = Image.Type.Sliced;
            cardImg.color = new Color(0.24f, 0.19f, 0.14f, 0.99f);
            var sh = card.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(0f, -10f);

            // Duct-tape strips on corners
            CreateTape(card.transform, "MenuTapeL", new Vector2(0f, 1f), new Vector2(22f, -10f), 28f);
            CreateTape(card.transform, "MenuTapeR", new Vector2(1f, 1f), new Vector2(-22f, -10f), -28f);

            _titleText = CreateText(card.transform, "Title", "CUIDACOCHES SIMULATOR", new Vector2(0f, 192f), new Vector2(420f, 40f), 26, font, new Color(1f, 0.84f, 0.24f), FontStyle.Bold);
            _subtitleText = CreateText(card.transform, "Subtitle", "Sobreviví la cuadra · Armá tu imperio", new Vector2(0f, 158f), new Vector2(420f, 24f), 13, font, new Color(0.88f, 0.85f, 0.78f), FontStyle.Normal);

            // Main buttons view
            _mainView = new GameObject("MainView", typeof(RectTransform));
            _mainView.transform.SetParent(card.transform, false);
            Stretch(_mainView);

            _continueBtn = CreatePillButton(_mainView.transform, "BtnContinue", "Continuar partida", new Vector2(0f, 76f), new Vector2(320f, 48f), font, new Color(0.16f, 0.52f, 0.30f, 1f), OnContinueClicked, out _continueLabel);
            CreatePillButton(_mainView.transform, "BtnNewGame", "Nueva partida", new Vector2(0f, 14f), new Vector2(320f, 48f), font, new Color(0.76f, 0.48f, 0.12f, 1f), OnOpenNewGameTraits, out _newGameLabel);
            CreatePillButton(_mainView.transform, "BtnLang", "Idioma: Español", new Vector2(0f, -48f), new Vector2(320f, 46f), font, new Color(0.18f, 0.28f, 0.42f, 1f), OnToggleLanguage, out _langLabel);
            CreatePillButton(_mainView.transform, "BtnQuit", "Salir", new Vector2(0f, -110f), new Vector2(320f, 46f), font, new Color(0.50f, 0.17f, 0.17f, 1f), OnQuitClicked, out _quitLabel);

            // Starting Trait selector view
            _traitView = new GameObject("TraitView", typeof(RectTransform));
            _traitView.transform.SetParent(card.transform, false);
            Stretch(_traitView);

            _traitHeaderText = CreateText(_traitView.transform, "TraitHeader", "Elegí tu rasgo inicial:", new Vector2(0f, 114f), new Vector2(400f, 26f), 15, font, new Color(1f, 0.88f, 0.45f), FontStyle.Bold);

            _traitCardBgs[0] = CreateTraitOption(_traitView.transform, "TraitNone", StartingTraitId.None, "Callejero Común — Balance estándar", new Vector2(0f, 68f), font);
            _traitCardBgs[1] = CreateTraitOption(_traitView.transform, "TraitAlcoholic", StartingTraitId.FunctionalAlcoholic, "Alcohólico Funcional — Mayor adicción al alcohol", new Vector2(0f, 16f), font);
            _traitCardBgs[2] = CreateTraitOption(_traitView.transform, "TraitBoxer", StartingTraitId.ExBoxer, "Ex-Boxeador — +20 HP y +25% daño cuerpo a cuerpo", new Vector2(0f, -36f), font);
            _traitCardBgs[3] = CreateTraitOption(_traitView.transform, "TraitNoTent", StartingTraitId.NoTentHardMode, "Sin Carpa (Hardcore) — Arrancás solo con cartón", new Vector2(0f, -88f), font);

            CreatePillButton(_traitView.transform, "BtnStartTrait", "EMPEZAR EN LA CALLE", new Vector2(72f, -158f), new Vector2(216f, 44f), font, new Color(0.16f, 0.54f, 0.30f, 1f), OnStartNewGameConfirmed, out _startTraitBtnLabel);
            CreatePillButton(_traitView.transform, "BtnBackTrait", "Volver", new Vector2(-118f, -158f), new Vector2(130f, 44f), font, new Color(0.24f, 0.26f, 0.32f, 1f), ShowMainView, out _backTraitBtnLabel);

            _traitView.SetActive(false);
            rootGo.SetActive(false);
        }

        private Image CreateTraitOption(Transform parent, string name, StartingTraitId trait, string label, Vector2 pos, Font font)
        {
            var btn = CreatePillButton(parent, name, label, pos, new Vector2(390f, 44f), font, new Color(0.12f, 0.14f, 0.19f, 0.96f), () => SelectTrait(trait), out var txt);
            txt.fontSize = 12;
            return btn.GetComponent<Image>();
        }

        private void RefreshTraitHighlights()
        {
            StartingTraitId[] order = { StartingTraitId.None, StartingTraitId.FunctionalAlcoholic, StartingTraitId.ExBoxer, StartingTraitId.NoTentHardMode };
            for (int i = 0; i < _traitCardBgs.Length; i++)
            {
                if (_traitCardBgs[i] == null) continue;
                _traitCardBgs[i].color = order[i] == _selectedTrait
                    ? new Color(0.68f, 0.44f, 0.10f, 1f)
                    : new Color(0.12f, 0.14f, 0.19f, 0.96f);
            }
        }

        private void RefreshLabels()
        {
            bool isEn = CoreServices.LocaleService != null && CoreServices.LocaleService.CurrentLocaleCode == "en";
            var bootstrap = FindAnyObjectByType<GameBootstrap>();
            bool hasSave = bootstrap != null && bootstrap.SaveManager != null && bootstrap.SaveManager.HasSave();

            if (_continueBtn != null) _continueBtn.interactable = hasSave;
            if (_continueLabel != null)
            {
                _continueLabel.text = hasSave
                    ? (isEn ? "Continue Game" : "Continuar partida")
                    : (isEn ? "Continue (No Save)" : "Continuar (Sin partida)");
            }
            if (_subtitleText != null) _subtitleText.text = isEn ? "Survive the block · Build your street empire" : "Sobreviví la cuadra · Armá tu imperio";
            if (_newGameLabel != null) _newGameLabel.text = isEn ? "New Game" : "Nueva partida";
            if (_langLabel != null) _langLabel.text = isEn ? "Language: English" : "Idioma: Español";
            if (_quitLabel != null) _quitLabel.text = isEn ? "Quit" : "Salir";
            if (_traitHeaderText != null) _traitHeaderText.text = isEn ? "Choose your starting trait:" : "Elegí tu rasgo inicial:";
            if (_startTraitBtnLabel != null) _startTraitBtnLabel.text = isEn ? "HIT THE STREET" : "EMPEZAR EN LA CALLE";
            if (_backTraitBtnLabel != null) _backTraitBtnLabel.text = isEn ? "Back" : "Volver";
        }

        private static void Stretch(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void CreateTape(Transform parent, string name, Vector2 anchor, Vector2 pos, float angle)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(88f, 22f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetDuctTapeSprite();
            img.color = new Color(0.11f, 0.12f, 0.15f, 0.94f);
            img.raycastTarget = false;
        }

        private static Button CreatePillButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Font font, Color color, UnityEngine.Events.UnityAction onClick, out Text labelText)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetRoundedRect(12);
            img.type = Image.Type.Sliced;
            img.color = color;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.20f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            labelText = CreateText(go.transform, "Label", label, Vector2.zero, size - new Vector2(16f, 6f), 14, font, Color.white, FontStyle.Bold);
            return btn;
        }

        private static Text CreateText(Transform parent, string name, string content, Vector2 pos, Vector2 size, int fontSize, Font font, Color color, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;
            txt.text = content;
            return txt;
        }
    }
}
