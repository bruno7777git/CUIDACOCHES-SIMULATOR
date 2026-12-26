using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.UI
{
    /// <summary>Panel HUD Croto de Blackjack: apuestas, cartas, Pedir/Plantarse/Doblar/Salir.</summary>
    public class BlackjackPanelUI : MonoBehaviour, IBlackjackPanelHost
    {
        [SerializeField] private Font uiFont;
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private GaritoRaidController raidController;
        [SerializeField] private InputActionAsset inputActions;

        private BlackjackEngine _engine;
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
        private int _selectedBet = 25;

        private RectTransform _panelRoot;
        private Text _cardsText;
        private Text _resultText;
        private Text _betText;

        public bool IsOpen => _isOpen;
        public BlackjackEngine Engine => _engine;

        public void Configure(
            BlackjackEngine engine,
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
            GamblingPanelRegistry.BlackjackHost = this;
        }

        private void OnDisable()
        {
            if (ReferenceEquals(GamblingPanelRegistry.BlackjackHost, this))
            {
                GamblingPanelRegistry.BlackjackHost = null;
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

        public bool OpenBlackjack()
        {
            ResolveDependencies();
            if (_wallet == null) return false;
            if (_engine == null) _engine = new BlackjackEngine();
            Open();
            return _isOpen;
        }

        public void Open()
        {
            EnsureBuilt();
            ResolveDependencies();
            if (_engine == null) _engine = new BlackjackEngine();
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
            if (_engine != null && _engine.IsRoundActive) _engine.CancelOrAbandonRound();
            _isOpen = false;
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            if (_fps != null)
            {
                _fps.SetPauseSuppressed(_savedPauseSuppressed);
                _fps.SetMovementLocked(_savedMovementLocked);
            }
            _overlayMap?.Disable();
        }

        public bool StartBet(int bet)
        {
            if (!_isOpen || _engine == null || _wallet == null || _engine.IsRoundActive) return false;
            _selectedBet = bet;
            bool ok = _engine.StartRound(bet, _wallet);
            RefreshUi();
            return ok;
        }

        public bool StartAllIn()
        {
            if (_wallet == null) return false;
            int amount = Mathf.Clamp(_wallet.Balance, BlackjackEngine.MinBetValue, BlackjackEngine.MaxBetValue);
            return StartBet(amount);
        }

        private void BetAll()
        {
            StartAllIn();
        }

        public bool Hit()
        {
            if (!_isOpen || _engine == null || !_engine.IsRoundActive) return false;
            _engine.Hit();
            RefreshUi();
            NotifyRoundIfResolved();
            return true;
        }

        public bool Stand()
        {
            if (!_isOpen || _engine == null || !_engine.IsRoundActive) return false;
            _engine.Stand(_wallet);
            RefreshUi();
            NotifyRoundIfResolved();
            return true;
        }

        public bool TryDouble()
        {
            if (!_isOpen || _engine == null || !_engine.IsRoundActive) return false;
            bool ok = _engine.TryDouble(_wallet);
            RefreshUi();
            if (ok) NotifyRoundIfResolved();
            return ok;
        }

        private void NotifyRoundIfResolved()
        {
            if (_raid != null && _engine != null && !_engine.IsRoundActive)
            {
                _raid.NotifyRoundPlayed();
            }
        }

        private void Update()
        {
            if (!_isOpen) return;
            bool closePressed = _closeAction != null && _closeAction.WasPressedThisFrame();
            if (!closePressed && Keyboard.current != null) closePressed = Keyboard.current.escapeKey.wasPressedThisFrame;
            if (closePressed) Close();
        }

        private void RefreshUi()
        {
            if (_cardsText == null) return;
            if (_engine == null)
            {
                _cardsText.text = string.Empty;
                _resultText.text = string.Empty;
                return;
            }
            _cardsText.text = "Vos: " + FormatHand(_engine.PlayerHand) + "  (" + _engine.PlayerScore + ")\n" +
                              "Croupier: " + FormatHand(_engine.DealerHand) + "  (" + _engine.DealerScore + ")";
            if (_engine.IsRoundActive)
            {
                _resultText.text = "Apuesta $" + _engine.CurrentBet + " - Pedir / Plantarse / Doblar";
            }
            else
            {
                var result = _engine.LastResult;
                _resultText.text = result.Bet > 0
                    ? OutcomeLabel(result.Outcome) + " - Pago $" + result.Payout
                    : "Elegi una apuesta";
            }
            if (_betText != null) _betText.text = "Apuesta elegida: $" + _selectedBet;
        }

        private static string FormatHand(System.Collections.Generic.IReadOnlyList<PlayingCard> hand)
        {
            if (hand == null || hand.Count == 0) return "-";
            var sb = new StringBuilder();
            for (int i = 0; i < hand.Count; i++)
            {
                if (i > 0) sb.Append(' ');
                var card = hand[i];
                switch (card.Rank)
                {
                    case PlayingCardRank.Ace: sb.Append('A'); break;
                    case PlayingCardRank.Jack: sb.Append('J'); break;
                    case PlayingCardRank.Queen: sb.Append('Q'); break;
                    case PlayingCardRank.King: sb.Append('K'); break;
                    default: sb.Append((int)card.Rank); break;
                }
            }
            return sb.ToString();
        }

        private static string OutcomeLabel(BlackjackOutcome outcome)
        {
            switch (outcome)
            {
                case BlackjackOutcome.PlayerBlackjack: return "Blackjack 3:2!";
                case BlackjackOutcome.PlayerWin: return "Ganaste";
                case BlackjackOutcome.Push: return "Empate";
                case BlackjackOutcome.PlayerBust: return "Te pasaste";
                default: return "Perdiste";
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var panelGo = new GameObject("BlackjackPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            _panelRoot = panelGo.GetComponent<RectTransform>();
            _panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRoot.pivot = new Vector2(0.5f, 0.5f);
            _panelRoot.anchoredPosition = Vector2.zero;
            _panelRoot.sizeDelta = new Vector2(540f, 430f);
            var bg = panelGo.AddComponent<Image>();
            bg.sprite = ProceduralUiSprites.GetWornFeltSprite();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.11f, 0.28f, 0.16f, 0.98f);
            var shadow = panelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(0f, -8f);
            var woodBorder = panelGo.AddComponent<Outline>();
            woodBorder.effectColor = new Color(0.38f, 0.24f, 0.12f, 0.95f);
            woodBorder.effectDistance = new Vector2(3f, -3f);

            CreateText(panelGo.transform, "Title", "BLACKJACK - GARITO", new Vector2(0f, 185f), new Vector2(480f, 30f), 21, font, new Color(1f, 0.85f, 0.25f));
            _cardsText = CreateText(panelGo.transform, "Cards", string.Empty, new Vector2(0f, 105f), new Vector2(480f, 90f), 18, font, new Color(0.9f, 0.94f, 1f));
            _betText = CreateText(panelGo.transform, "Bet", string.Empty, new Vector2(0f, 45f), new Vector2(480f, 24f), 14, font, new Color(0.85f, 0.9f, 0.75f));
            _resultText = CreateText(panelGo.transform, "Result", string.Empty, new Vector2(0f, 5f), new Vector2(480f, 28f), 16, font, new Color(1f, 0.72f, 0.3f));

            CreateButton(panelGo.transform, "Bet10", "$10", new Vector2(-225f, -45f), new Vector2(82f, 32f), () => StartBet(10), font);
            CreateButton(panelGo.transform, "Bet25", "$25", new Vector2(-135f, -45f), new Vector2(82f, 32f), () => StartBet(25), font);
            CreateButton(panelGo.transform, "Bet50", "$50", new Vector2(-45f, -45f), new Vector2(82f, 32f), () => StartBet(50), font);
            CreateButton(panelGo.transform, "Bet100", "$100", new Vector2(45f, -45f), new Vector2(82f, 32f), () => StartBet(100), font);
            CreateButton(panelGo.transform, "Bet250", "$250", new Vector2(135f, -45f), new Vector2(82f, 32f), () => StartBet(250), font);
            CreateButton(panelGo.transform, "BetAll", "TODO", new Vector2(225f, -45f), new Vector2(82f, 32f), BetAll, font);

            CreateButton(panelGo.transform, "Hit", "PEDIR", new Vector2(-180f, -105f), new Vector2(110f, 36f), () => Hit(), font);
            CreateButton(panelGo.transform, "Stand", "PLANTARSE", new Vector2(-60f, -105f), new Vector2(110f, 36f), () => Stand(), font);
            CreateButton(panelGo.transform, "Double", "DOBLAR", new Vector2(60f, -105f), new Vector2(110f, 36f), () => TryDouble(), font);
            CreateButton(panelGo.transform, "Close", "SALIR", new Vector2(180f, -105f), new Vector2(110f, 36f), Close, font);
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
            img.color = new Color(0.17f, 0.21f, 0.29f, 1f);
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
