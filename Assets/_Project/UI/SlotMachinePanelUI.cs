using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Data.Gambling;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.UI
{
    /// <summary>Panel compacto de Tragaperras: 3 rodillos, apuesta y Jackpot.</summary>
    public class SlotMachinePanelUI : MonoBehaviour, ISlotsPanelHost
    {
        [SerializeField] private Font uiFont;
        [SerializeField] private SlotMachineConfigSO config;
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private GaritoRaidController raidController;
        [SerializeField] private InputActionAsset inputActions;

        private SlotMachineEngine _engine;
        private WalletSystem _wallet;
        private FirstPersonController _fps;
        private GaritoRaidController _raid;
        private InputActionMap _overlayMap;
        private InputAction _closeAction;
        private bool _raidSubscribed;
        private bool _built;
        private bool _isOpen;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;
        private int _bet = 5;

        private RectTransform _panelRoot;
        private Text _reelsText;
        private Text _resultText;
        private Text _betText;

        public bool IsOpen => _isOpen;
        public int CurrentBet => _bet;

        public void Configure(
            SlotMachineEngine engine,
            WalletSystem wallet,
            FirstPersonController fps = null,
            GaritoRaidController raid = null,
            InputActionAsset actions = null)
        {
            _engine = engine;
            _wallet = wallet;
            if (fps != null) _fps = fps;
            if (raid != null) _raid = raid;
            if (actions != null) inputActions = actions;
            BindInput();
            SubscribeRaid();
        }

        private void Awake()
        {
            EnsureBuilt();
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            BindInput();
        }

        private void OnEnable()
        {
            GamblingPanelRegistry.SlotsHost = this;
        }

        private void OnDisable()
        {
            if (ReferenceEquals(GamblingPanelRegistry.SlotsHost, this))
            {
                GamblingPanelRegistry.SlotsHost = null;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeRaid();
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _overlayMap = inputActions.FindActionMap("OverlayUI", false);
            _closeAction = _overlayMap != null ? _overlayMap.FindAction("Close", false) : null;
        }

        private void ResolveDependencies()
        {
            if (_fps == null) _fps = playerController != null ? playerController : FindAnyObjectByType<FirstPersonController>();
            if (_raid == null) _raid = raidController != null ? raidController : FindAnyObjectByType<GaritoRaidController>();
            if (_wallet == null)
            {
                var bootstrap = FindAnyObjectByType<GameBootstrap>();
                if (bootstrap != null) _wallet = bootstrap.Wallet;
            }
            SubscribeRaid();
        }

        private void SubscribeRaid()
        {
            if (_raid == null || _raidSubscribed) return;
            _raidSubscribed = true;
            _raid.RaidStarted += HandleRaidStarted;
        }

        private void UnsubscribeRaid()
        {
            if (_raid == null || !_raidSubscribed) return;
            _raidSubscribed = false;
            _raid.RaidStarted -= HandleRaidStarted;
        }

        private void HandleRaidStarted()
        {
            if (_isOpen) Close();
        }

        public bool OpenSlots()
        {
            ResolveDependencies();
            if (_wallet == null) return false;
            if (_engine == null) _engine = new SlotMachineEngine(config);
            Open();
            return _isOpen;
        }

        public void Open()
        {
            EnsureBuilt();
            ResolveDependencies();
            if (_engine == null) _engine = new SlotMachineEngine(config);
            _isOpen = true;
            if (_fps != null)
            {
                _savedMovementLocked = _fps.IsMovementLocked;
                _savedPauseSuppressed = _fps.IsPauseSuppressed;
                _fps.SetMovementLocked(true);
                _fps.SetPauseSuppressed(true);
            }
            _overlayMap?.Enable();
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(true);
            RefreshUi();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            if (_fps != null)
            {
                _fps.SetPauseSuppressed(_savedPauseSuppressed);
                _fps.SetMovementLocked(_savedMovementLocked);
            }
            _overlayMap?.Disable();
        }

        public bool SetBet(int bet)
        {
            if (_engine == null) return false;
            if (bet < _engine.MinBet || bet > _engine.MaxBet) return false;
            _bet = bet;
            RefreshUi();
            return true;
        }

        public bool Spin()
        {
            if (!_isOpen || _engine == null || _wallet == null) return false;
            var result = _engine.TrySpin(_bet, _wallet);
            if (result.Success)
            {
                RefreshUi(result);
                if (_raid != null) _raid.NotifyRoundPlayed();
            }
            else
            {
                RefreshUi();
            }
            return result.Success;
        }

        private void Update()
        {
            if (!_isOpen) return;
            bool closePressed = _closeAction != null && _closeAction.WasPressedThisFrame();
            if (!closePressed && Keyboard.current != null) closePressed = Keyboard.current.escapeKey.wasPressedThisFrame;
            if (closePressed) Close();
        }

        private void RefreshUi(SlotSpinResult? lastResult = null)
        {
            if (_reelsText == null) return;
            _betText.text = "Apuesta: $" + _bet;
            if (lastResult.HasValue)
            {
                var r = lastResult.Value;
                _reelsText.text = SymbolLabel(r.Symbols[0]) + " | " + SymbolLabel(r.Symbols[1]) + " | " + SymbolLabel(r.Symbols[2]);
                _resultText.text = r.IsJackpot
                    ? "JACKPOT 777 CROTO! +$" + r.Payout
                    : (r.Payout > 0 ? "Ganaste $" + r.Payout : "Sin suerte");
            }
            else
            {
                _reelsText.text = "- | - | -";
                _resultText.text = "Elegi apuesta y tira la palanca";
            }
        }

        private static string SymbolLabel(SlotSymbol symbol)
        {
            switch (symbol)
            {
                case SlotSymbol.Limon: return "LIMON";
                case SlotSymbol.Birra: return "BIRRA";
                case SlotSymbol.Pucho: return "PUCHO";
                case SlotSymbol.Auto: return "AUTO";
                case SlotSymbol.LlaveValet: return "LLAVE";
                case SlotSymbol.Billete: return "BILLETE";
                default: return "777";
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var panelGo = new GameObject("SlotMachinePanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            _panelRoot = panelGo.GetComponent<RectTransform>();
            _panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRoot.pivot = new Vector2(0.5f, 0.5f);
            _panelRoot.anchoredPosition = Vector2.zero;
            _panelRoot.sizeDelta = new Vector2(500f, 340f);
            var bg = panelGo.AddComponent<Image>();
            bg.sprite = ProceduralUiSprites.GetRoundedRect(20);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.12f, 0.07f, 0.14f, 0.98f);
            var shadow = panelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(0f, -8f);
            var neonRim = panelGo.AddComponent<Outline>();
            neonRim.effectColor = new Color(0.95f, 0.65f, 0.16f, 0.88f);
            neonRim.effectDistance = new Vector2(2f, -2f);

            CreateText(panelGo.transform, "Title", "TRAGAPERRAS - GARITO", new Vector2(0f, 140f), new Vector2(440f, 30f), 21, font, new Color(1f, 0.85f, 0.25f));
            _reelsText = CreateText(panelGo.transform, "Reels", string.Empty, new Vector2(0f, 70f), new Vector2(440f, 44f), 24, font, new Color(0.95f, 0.95f, 1f));
            _resultText = CreateText(panelGo.transform, "Result", string.Empty, new Vector2(0f, 25f), new Vector2(440f, 28f), 16, font, new Color(1f, 0.72f, 0.3f));
            _betText = CreateText(panelGo.transform, "Bet", string.Empty, new Vector2(0f, -10f), new Vector2(440f, 22f), 14, font, new Color(0.85f, 0.9f, 0.75f));

            CreateButton(panelGo.transform, "Bet5", "$5", new Vector2(-170f, -55f), new Vector2(76f, 32f), () => SetBet(5), font);
            CreateButton(panelGo.transform, "Bet10", "$10", new Vector2(-85f, -55f), new Vector2(76f, 32f), () => SetBet(10), font);
            CreateButton(panelGo.transform, "Bet25", "$25", new Vector2(0f, -55f), new Vector2(76f, 32f), () => SetBet(25), font);
            CreateButton(panelGo.transform, "Bet50", "$50", new Vector2(85f, -55f), new Vector2(76f, 32f), () => SetBet(50), font);
            CreateButton(panelGo.transform, "Spin", "GIRAR", new Vector2(-70f, -110f), new Vector2(130f, 38f), () => Spin(), font);
            CreateButton(panelGo.transform, "Close", "SALIR", new Vector2(70f, -110f), new Vector2(130f, 38f), Close, font);
        }

        private Text CreateText(Transform parent, string name, string content, Vector2 pos, Vector2 size, int fontSize, Font font, Color color)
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
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private void CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, System.Action onClick, Font font)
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
            img.color = new Color(0.22f, 0.12f, 0.24f, 1f);
            var button = go.AddComponent<Button>();
            var text = CreateText(go.transform, "Label", label, Vector2.zero, size, 13, font, Color.white);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            if (onClick != null) button.onClick.AddListener(() => onClick());
        }
    }
}
