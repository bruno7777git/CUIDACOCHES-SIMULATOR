using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Localization;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Mesa visual de Blackjack del Garito (760x540): fieltro verde gastado con marco de madera,
    /// mazo visible, cartas reales abanicadas con animación de reparto y volteo de la carta oculta del croupier.
    /// </summary>
    public class BlackjackPanelUI : MonoBehaviour, IBlackjackPanelHost
    {
        private const float CardWidth = 76f;
        private const float CardHeight = 108f;
        private const float FlyDuration = 0.30f;
        private const float FlipDuration = 0.28f;
        private const float DealStagger = 0.07f;
        public const float AutoClearDelaySeconds = 3.0f;

        private static readonly int[] BetAmounts = { 10, 25, 50, 100, 250 };
        private static readonly Color[] BetChipColors =
        {
            new Color(0.82f, 0.20f, 0.18f, 1f), // $10 rojo
            new Color(0.18f, 0.62f, 0.30f, 1f), // $25 verde
            new Color(0.18f, 0.44f, 0.80f, 1f), // $50 azul
            new Color(0.20f, 0.20f, 0.24f, 1f), // $100 negro
            new Color(0.52f, 0.22f, 0.72f, 1f)  // $250 purpura
        };
        private static readonly Color RedSuitColor = new Color(0.80f, 0.12f, 0.18f, 1f);
        private static readonly Color DarkSuitColor = new Color(0.11f, 0.13f, 0.17f, 1f);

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
        private int _lastDisplayedPot;
        private float _uiClock;
        private float _autoClearTimer = -1f;
        private Font _activeFont;

        // UI refs
        private RectTransform _panelRoot;
        private GameObject _backdropRoot;
        private Text _titleText;
        private Text _rulesText;
        private Text _dealerLabelText;
        private Text _playerLabelText;
        private Text _allInLabelText;
        private Text _shoeLabelText;
        private Button _closeButton;
        private LocaleService _boundLocale;
        private RectTransform _shoeAnchor;
        private RectTransform _dealerHandRoot;
        private RectTransform _playerHandRoot;
        private Text _balanceText;
        private Text _dealerScoreText;
        private Outline _dealerScoreOutline;
        private Text _playerScoreText;
        private Outline _playerScoreOutline;
        private Text _potText;
        private Image _potChipImage;
        private Text _resultText;
        private Text _betText;
        private Button _hitButton;
        private Button _standButton;
        private Button _doubleButton;

        private readonly List<CardView> _dealerCardViews = new List<CardView>();
        private readonly List<CardView> _playerCardViews = new List<CardView>();
        private readonly List<BetChipButton> _betButtons = new List<BetChipButton>();
        private Button _allInButton;
        private Outline _allInHighlight;

        public bool IsOpen => _isOpen;
        public BlackjackEngine Engine => _engine;
        public int PlayerCardCount => _playerCardViews.Count;
        public int DealerCardCount => _dealerCardViews.Count;
        public bool IsDealerHoleCardHidden => _dealerCardViews.Count > 1 && _dealerCardViews[1].IsFaceDown;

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
            if (_isOpen) Close();
            if (ReferenceEquals(GamblingPanelRegistry.BlackjackHost, this))
            {
                GamblingPanelRegistry.BlackjackHost = null;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeRaid();
            if (_boundLocale != null)
            {
                _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
                _boundLocale = null;
            }
        }

        private void BindLocale()
        {
            var target = CoreServices.LocaleService;
            if (object.ReferenceEquals(_boundLocale, target)) return;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = target;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            if (_isOpen) RefreshUi(false);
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
            BindLocale();
            ResolveDependencies();
            if (_engine == null) _engine = new BlackjackEngine();
            _isOpen = true;
            _autoClearTimer = -1f;
            if (_fps != null)
            {
                _savedMovementLocked = _fps.IsMovementLocked;
                _savedPauseSuppressed = _fps.IsPauseSuppressed;
                _fps.SetMovementLocked(true);
                _fps.SetPauseSuppressed(true);
            }
            _overlayMap?.Enable();
            if (_backdropRoot != null) _backdropRoot.SetActive(true);
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(true);
            RefreshUi(true);
        }

        public void Close()
        {
            if (!_isOpen) return;
            if (_engine != null && _engine.IsRoundActive) _engine.CancelOrAbandonRound();
            _isOpen = false;
            _autoClearTimer = -1f;
            ClearCardList(_dealerCardViews);
            ClearCardList(_playerCardViews);
            if (_backdropRoot != null) _backdropRoot.SetActive(false);
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            if (_fps != null)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    _fps.SuppressPauseForCurrentFrame();
                }
                _fps.SetPauseSuppressed(_savedPauseSuppressed);
                _fps.SetMovementLocked(_savedMovementLocked);
            }
            _overlayMap?.Disable();
        }

        public bool StartBet(int bet)
        {
            if (!_isOpen || _engine == null || _wallet == null || _engine.IsRoundActive) return false;
            int balanceBefore = _wallet.Balance;
            bool ok = _engine.StartRound(bet, _wallet);
            if (!ok)
            {
                RefreshUi(false);
                if (_resultText != null)
                {
                    _resultText.text = balanceBefore < bet
                        ? Loc("blackjack_insufficient_funds", "Saldo insuficiente")
                        : Loc("blackjack_invalid_bet", "Apuesta invalida");
                    _resultText.color = new Color(1f, 0.42f, 0.36f, 1f);
                }
                return false;
            }
            _selectedBet = bet;
            _lastDisplayedPot = bet;
            _autoClearTimer = -1f;
            RefreshUi(true);
            NotifyRoundIfResolved();
            return true;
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
            RefreshUi(false);
            NotifyRoundIfResolved();
            return true;
        }

        public bool Stand()
        {
            if (!_isOpen || _engine == null || !_engine.IsRoundActive) return false;
            _engine.Stand(_wallet);
            RefreshUi(false);
            NotifyRoundIfResolved();
            return true;
        }

        public bool TryDouble()
        {
            if (!_isOpen || _engine == null || !_engine.IsRoundActive) return false;
            bool ok = _engine.TryDouble(_wallet);
            if (ok && _engine.LastResult.Bet > 0) _lastDisplayedPot = _engine.LastResult.Bet;
            RefreshUi(false);
            if (ok) NotifyRoundIfResolved();
            return ok;
        }

        private void NotifyRoundIfResolved()
        {
            if (_engine != null && !_engine.IsRoundActive)
            {
                _autoClearTimer = AutoClearDelaySeconds;
                if (_raid != null)
                {
                    _raid.NotifyRoundPlayed();
                }
            }
        }

        public void TickAutoClear(float deltaTime)
        {
            if (_autoClearTimer <= 0f || _engine == null || _engine.IsRoundActive) return;
            _autoClearTimer -= Mathf.Max(0f, deltaTime);
            if (_autoClearTimer <= 0f)
            {
                _autoClearTimer = -1f;
                ClearTable();
            }
        }

        public void ClearTable()
        {
            _autoClearTimer = -1f;
            _lastDisplayedPot = 0;
            ClearCardList(_dealerCardViews);
            ClearCardList(_playerCardViews);

            if (_dealerScoreText != null)
            {
                _dealerScoreText.text = "-";
                if (_dealerScoreOutline != null) _dealerScoreOutline.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.45f);
            }
            if (_playerScoreText != null)
            {
                _playerScoreText.text = "-";
                if (_playerScoreOutline != null) _playerScoreOutline.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.45f);
            }
            if (_potChipImage != null) _potChipImage.gameObject.SetActive(false);
            if (_potText != null) _potText.text = string.Empty;
            if (_resultText != null)
            {
                _resultText.text = Loc("blackjack_pick_chip", "Elegi una ficha para apostar");
                _resultText.color = new Color(0.95f, 0.86f, 0.58f, 1f);
            }
        }

        private void Update()
        {
            if (!_isOpen) return;
            bool closePressed = _closeAction != null && _closeAction.WasPressedThisFrame();
            if (!closePressed && Keyboard.current != null) closePressed = Keyboard.current.escapeKey.wasPressedThisFrame;
            if (closePressed)
            {
                Close();
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _uiClock += dt;
            AnimateCardList(_dealerCardViews, dt);
            AnimateCardList(_playerCardViews, dt);
            TickAutoClear(dt);

            // Subtle golden shimmer on player badge when holding 21
            if (_playerScoreOutline != null && _engine != null && _engine.PlayerScore == 21 && _engine.PlayerHand.Count >= 2)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(_uiClock * 7f);
                _playerScoreOutline.effectColor = Color.Lerp(new Color(0.95f, 0.72f, 0.16f, 0.9f), new Color(1f, 0.96f, 0.45f, 1f), pulse);
            }
        }

        private void RefreshUi(bool forceFreshDeal)
        {
            EnsureBuilt();
            if (_engine == null) return;

            RefreshStaticLabels();
            bool roundActive = _engine.IsRoundActive;
            int balance = _wallet != null ? _wallet.Balance : 0;
            if (_balanceText != null) _balanceText.text = Format(Loc("blackjack_balance", "SALDO: ${0}"), balance);

            // Sync visual card hands
            bool hideDealerHole = roundActive && _engine.DealerHand.Count >= 2;
            SyncHand(_playerHandRoot, _playerCardViews, _engine.PlayerHand, false, forceFreshDeal, 0);
            SyncHand(_dealerHandRoot, _dealerCardViews, _engine.DealerHand, hideDealerHole, forceFreshDeal, 1);

            // Dealer score badge: show only first visible card + "?" while hole card is hidden
            if (_dealerScoreText != null)
            {
                if (_engine.DealerHand.Count == 0)
                {
                    _dealerScoreText.text = "-";
                    _dealerScoreOutline.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.45f);
                }
                else if (hideDealerHole)
                {
                    int visibleVal = _engine.DealerHand[0].Value;
                    _dealerScoreText.text = visibleVal + " + ?";
                    _dealerScoreOutline.effectColor = new Color(0.95f, 0.78f, 0.28f, 0.70f);
                }
                else
                {
                    int dScore = _engine.DealerScore;
                    _dealerScoreText.text = dScore.ToString();
                    _dealerScoreOutline.effectColor = dScore > 21
                        ? new Color(1f, 0.32f, 0.28f, 0.95f)
                        : (dScore == 21 ? new Color(1f, 0.86f, 0.22f, 1f) : new Color(0.85f, 0.72f, 0.35f, 0.65f));
                }
            }

            // Player score badge
            if (_playerScoreText != null)
            {
                int pScore = _engine.PlayerScore;
                if (_engine.PlayerHand.Count == 0)
                {
                    _playerScoreText.text = "-";
                    _playerScoreOutline.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.45f);
                }
                else
                {
                    _playerScoreText.text = _engine.IsNaturalBlackjack ? "BJ 21" : pScore.ToString();
                    _playerScoreOutline.effectColor = pScore > 21
                        ? new Color(1f, 0.32f, 0.28f, 0.95f)
                        : (pScore == 21 ? new Color(1f, 0.88f, 0.24f, 1f) : new Color(0.36f, 0.88f, 0.54f, 0.80f));
                }
            }

            // Center pot chip
            int pot = roundActive
                ? _engine.CurrentBet
                : (_engine.LastResult.Bet > 0 ? _engine.LastResult.Bet : _lastDisplayedPot);
            if (pot > 0)
            {
                _potChipImage.gameObject.SetActive(true);
                _potChipImage.sprite = CasinoUiSprites.GetChipSprite(GetChipColorForAmount(pot));
                _potText.text = "$" + pot;
            }
            else
            {
                _potChipImage.gameObject.SetActive(false);
                _potText.text = string.Empty;
            }

            // Result banner
            if (_resultText != null)
            {
                if (roundActive)
                {
                    _resultText.text = Format(Loc("blackjack_bet_prompt", "Apuesta ${0} — Pedir / Plantarse / Doblar"), _engine.CurrentBet);
                    _resultText.color = new Color(1f, 0.88f, 0.45f, 1f);
                }
                else
                {
                    var result = _engine.LastResult;
                    if (result.Bet > 0)
                    {
                        _resultText.text = Format(Loc("blackjack_payout", "{0} — Pago ${1}"), OutcomeLabel(result.Outcome), result.Payout);
                        _resultText.color = OutcomeColor(result.Outcome);
                    }
                    else
                    {
                        _resultText.text = Loc("blackjack_pick_chip", "Elegi una ficha para apostar");
                        _resultText.color = new Color(0.95f, 0.86f, 0.58f, 1f);
                    }
                }
            }

            if (_betText != null) _betText.text = Format(Loc("blackjack_selected_bet", "Apuesta elegida: ${0}"), _selectedBet);

            // Update bet chips interactability & selection highlight
            for (int i = 0; i < _betButtons.Count; i++)
            {
                var bb = _betButtons[i];
                bb.Button.interactable = !roundActive;
                bb.Highlight.color = bb.Amount == _selectedBet
                    ? new Color(1f, 0.86f, 0.22f, 1f)
                    : new Color(1f, 1f, 1f, 0.08f);
            }
            if (_allInButton != null) _allInButton.interactable = !roundActive;
            if (_allInHighlight != null)
            {
                bool isAll = !System.Array.Exists(BetAmounts, a => a == _selectedBet);
                _allInHighlight.effectColor = isAll ? new Color(1f, 0.88f, 0.25f, 1f) : new Color(0.95f, 0.72f, 0.24f, 0.45f);
            }

            // Update action buttons
            bool canHit = roundActive && !_engine.IsNaturalBlackjack;
            bool canStand = roundActive;
            bool canDouble = roundActive && _engine.PlayerHand.Count == 2 && !_engine.IsNaturalBlackjack && _wallet != null && _wallet.Balance >= _engine.CurrentBet;
            SetActionButton(_hitButton, canHit, new Color(0.16f, 0.58f, 0.28f, 1f));
            SetActionButton(_standButton, canStand, new Color(0.76f, 0.48f, 0.12f, 1f));
            SetActionButton(_doubleButton, canDouble, new Color(0.18f, 0.40f, 0.72f, 1f));
        }

        private static void SetActionButton(Button btn, bool enabled, Color activeColor)
        {
            if (btn == null) return;
            btn.interactable = enabled;
            if (btn.targetGraphic != null)
            {
                btn.targetGraphic.color = enabled ? activeColor : new Color(0.20f, 0.24f, 0.22f, 0.55f);
            }
        }

        private void SyncHand(
            RectTransform handRoot,
            List<CardView> views,
            IReadOnlyList<PlayingCard> cards,
            bool hideHoleCard,
            bool forceFresh,
            int staggerGroup)
        {
            int count = cards != null ? cards.Count : 0;
            bool needsRebuild = forceFresh || count < views.Count;
            if (!needsRebuild)
            {
                for (int i = 0; i < views.Count; i++)
                {
                    if (views[i].Card.Rank != cards[i].Rank || views[i].Card.Suit != cards[i].Suit)
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }

            if (needsRebuild)
            {
                ClearCardList(views);
            }

            int prevCount = views.Count;
            for (int i = 0; i < count; i++)
            {
                bool shouldBeDown = hideHoleCard && i == 1;
                Vector2 targetPos = GetCardFanPosition(i, count, staggerGroup == 1);
                float targetRot = GetCardFanAngle(i, count, staggerGroup == 1);

                if (i < prevCount)
                {
                    var cv = views[i];
                    cv.TargetPos = targetPos;
                    cv.TargetRot = targetRot;
                    if (!Application.isPlaying)
                    {
                        cv.Rect.anchoredPosition = targetPos;
                        cv.Rect.localRotation = Quaternion.Euler(0f, 0f, targetRot);
                        cv.Rect.localScale = Vector3.one;
                        cv.SetFaceDownImmediate(shouldBeDown);
                    }
                    else if (cv.IsFaceDown != shouldBeDown)
                    {
                        cv.StartFlip(shouldBeDown);
                    }
                }
                else
                {
                    var cv = CreateCardView(handRoot, cards[i], shouldBeDown);
                    cv.TargetPos = targetPos;
                    cv.TargetRot = targetRot;

                    if (Application.isPlaying && _shoeAnchor != null)
                    {
                        Vector3 shoeWorld = _shoeAnchor.position;
                        Vector2 shoeLocal = handRoot.InverseTransformPoint(shoeWorld);
                        int orderIdx = (i - prevCount) * 2 + staggerGroup;
                        cv.StartFlyIn(shoeLocal, orderIdx * DealStagger);
                    }
                    else
                    {
                        cv.Rect.anchoredPosition = targetPos;
                        cv.Rect.localRotation = Quaternion.Euler(0f, 0f, targetRot);
                        cv.Rect.localScale = Vector3.one;
                    }

                    views.Add(cv);
                }
            }
        }

        private static Vector2 GetCardFanPosition(int index, int count, bool isDealer)
        {
            if (count <= 0) return Vector2.zero;
            float baseSpacing = count > 5 ? 44f : (count > 3 ? 56f : 68f);
            float spacing = count > 1 ? Mathf.Min(baseSpacing, 310f / (count - 1)) : 0f;
            float x = (index - (count - 1) * 0.5f) * spacing;
            float norm = count > 1 ? (index - (count - 1) * 0.5f) / ((count - 1) * 0.5f) : 0f;
            float arcY = (1f - norm * norm) * (isDealer ? -6f : 8f);
            return new Vector2(x, arcY);
        }

        private static float GetCardFanAngle(int index, int count, bool isDealer)
        {
            if (count <= 1) return 0f;
            float norm = (index - (count - 1) * 0.5f) / ((count - 1) * 0.5f);
            return norm * (isDealer ? 3.5f : -4.5f);
        }

        private static void AnimateCardList(List<CardView> views, float dt)
        {
            for (int i = 0; i < views.Count; i++)
            {
                views[i].Tick(dt);
            }
        }

        private void ClearCardList(List<CardView> views)
        {
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] != null && views[i].Root != null)
                {
                    views[i].Root.transform.SetParent(null, false);
                    if (Application.isPlaying) Destroy(views[i].Root);
                    else DestroyImmediate(views[i].Root);
                }
            }
            views.Clear();
        }

        private CardView CreateCardView(Transform parent, PlayingCard card, bool faceDown)
        {
            var root = new GameObject($"Card_{RankLabel(card.Rank)}_{card.Suit}", typeof(RectTransform));
            root.layer = parent.gameObject.layer;
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            SetCentered(rt, Vector2.zero, new Vector2(CardWidth, CardHeight));

            bool isRed = card.Suit == PlayingCardSuit.Hearts || card.Suit == PlayingCardSuit.Diamonds;
            Color ink = isRed ? RedSuitColor : DarkSuitColor;
            Sprite suitSprite = CasinoUiSprites.GetSuitSprite(card.Suit);
            string rankStr = RankLabel(card.Rank);

            // Front face
            var frontGo = new GameObject("Front", typeof(RectTransform));
            frontGo.layer = root.layer;
            frontGo.transform.SetParent(root.transform, false);
            SetStretch(frontGo.GetComponent<RectTransform>());
            var frontImg = frontGo.AddComponent<Image>();
            frontImg.sprite = CasinoUiSprites.GetCardFrontSprite();
            frontImg.type = Image.Type.Sliced;
            frontImg.raycastTarget = false;
            var frontShadow = frontGo.AddComponent<Shadow>();
            frontShadow.effectColor = new Color(0f, 0f, 0f, 0.48f);
            frontShadow.effectDistance = new Vector2(2f, -5f);

            // Top-left rank & suit
            var tlRank = CreateText(frontGo.transform, "RankTL", rankStr, new Vector2(-21f, 38f), new Vector2(28f, 22f), 15, _activeFont, ink);
            tlRank.fontStyle = FontStyle.Bold;
            CreateSuitImage(frontGo.transform, "SuitTL", suitSprite, ink, new Vector2(-21f, 21f), new Vector2(14f, 14f), 0f);

            // Large center suit icon
            CreateSuitImage(frontGo.transform, "SuitCenter", suitSprite, ink, Vector2.zero, new Vector2(38f, 38f), 0f);

            // Bottom-right rank & suit (upside down)
            var brRank = CreateText(frontGo.transform, "RankBR", rankStr, new Vector2(21f, -38f), new Vector2(28f, 22f), 15, _activeFont, ink);
            brRank.fontStyle = FontStyle.Bold;
            brRank.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            CreateSuitImage(frontGo.transform, "SuitBR", suitSprite, ink, new Vector2(21f, -21f), new Vector2(14f, 14f), 180f);

            // Back face
            var backGo = new GameObject("Back", typeof(RectTransform));
            backGo.layer = root.layer;
            backGo.transform.SetParent(root.transform, false);
            SetStretch(backGo.GetComponent<RectTransform>());
            var backImg = backGo.AddComponent<Image>();
            backImg.sprite = CasinoUiSprites.GetCardBackSprite();
            backImg.type = Image.Type.Sliced;
            backImg.raycastTarget = false;
            var backShadow = backGo.AddComponent<Shadow>();
            backShadow.effectColor = new Color(0f, 0f, 0f, 0.48f);
            backShadow.effectDistance = new Vector2(2f, -5f);

            var view = new CardView
            {
                Root = root,
                Rect = rt,
                Front = frontGo,
                Back = backGo,
                Card = card
            };
            view.SetFaceDownImmediate(faceDown);
            return view;
        }

        private static void CreateSuitImage(Transform parent, string name, Sprite sprite, Color tint, Vector2 pos, Vector2 size, float rotZ)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetCentered(rt, pos, size);
            rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static string RankLabel(PlayingCardRank rank)
        {
            switch (rank)
            {
                case PlayingCardRank.Ace: return "A";
                case PlayingCardRank.Jack: return "J";
                case PlayingCardRank.Queen: return "Q";
                case PlayingCardRank.King: return "K";
                default: return ((int)rank).ToString();
            }
        }

        private string OutcomeLabel(BlackjackOutcome outcome)
        {
            switch (outcome)
            {
                case BlackjackOutcome.PlayerBlackjack: return Loc("blackjack_outcome_blackjack", "BLACKJACK 3:2!");
                case BlackjackOutcome.PlayerWin: return Loc("blackjack_outcome_win", "GANASTE");
                case BlackjackOutcome.Push: return Loc("blackjack_outcome_push", "EMPATE");
                case BlackjackOutcome.PlayerBust: return Loc("blackjack_outcome_bust", "TE PASASTE");
                default: return Loc("blackjack_outcome_lose", "PERDISTE");
            }
        }

        private static Color OutcomeColor(BlackjackOutcome outcome)
        {
            switch (outcome)
            {
                case BlackjackOutcome.PlayerBlackjack: return new Color(1f, 0.88f, 0.22f, 1f);
                case BlackjackOutcome.PlayerWin: return new Color(0.36f, 0.96f, 0.56f, 1f);
                case BlackjackOutcome.Push: return new Color(0.95f, 0.85f, 0.45f, 1f);
                default: return new Color(1f, 0.42f, 0.36f, 1f);
            }
        }

        private static Color GetChipColorForAmount(int amount)
        {
            if (amount >= 250) return BetChipColors[4];
            if (amount >= 100) return BetChipColors[3];
            if (amount >= 50) return BetChipColors[2];
            if (amount >= 25) return BetChipColors[1];
            return BetChipColors[0];
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            _activeFont = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _backdropRoot = CreateModalBackdrop();

            // Outer Mahogany Wood Frame (760x540)
            var panelGo = new GameObject("BlackjackPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            _panelRoot = panelGo.GetComponent<RectTransform>();
            SetCentered(_panelRoot, Vector2.zero, new Vector2(760f, 540f));

            var woodBg = panelGo.AddComponent<Image>();
            woodBg.sprite = ProceduralUiSprites.GetRoundedRect(24);
            woodBg.type = Image.Type.Sliced;
            woodBg.color = new Color(0.28f, 0.16f, 0.08f, 0.99f);
            var shadow = panelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -10f);
            var brassRim = panelGo.AddComponent<Outline>();
            brassRim.effectColor = new Color(0.84f, 0.64f, 0.24f, 0.92f);
            brassRim.effectDistance = new Vector2(2.5f, -2.5f);

            // Inner worn green felt surface
            var feltGo = new GameObject("FeltTable", typeof(RectTransform));
            feltGo.layer = gameObject.layer;
            feltGo.transform.SetParent(panelGo.transform, false);
            SetCentered(feltGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(726f, 506f));
            var feltImg = feltGo.AddComponent<Image>();
            feltImg.sprite = ProceduralUiSprites.GetWornFeltSprite();
            feltImg.type = Image.Type.Sliced;
            feltImg.color = new Color(0.09f, 0.30f, 0.17f, 1f);
            var innerGold = feltGo.AddComponent<Outline>();
            innerGold.effectColor = new Color(0.82f, 0.66f, 0.26f, 0.55f);
            innerGold.effectDistance = new Vector2(1.5f, -1.5f);

            // Header: Title + Saldo badge (separated to avoid horizontal overlap)
            _titleText = CreateText(feltGo.transform, "Title", Loc("blackjack_title", "BLACKJACK — GARITO"), new Vector2(40f, 226f), new Vector2(300f, 28f), 20, _activeFont, new Color(1f, 0.86f, 0.28f, 1f));
            _titleText.fontStyle = FontStyle.Bold;
            _rulesText = CreateText(feltGo.transform, "TableRules", Loc("blackjack_rules", "BLACKJACK PAGA 3:2  •  CROUPIER PIDE HASTA 17"), new Vector2(40f, 203f), new Vector2(360f, 16f), 10, _activeFont, new Color(0.88f, 0.84f, 0.62f, 0.58f));
            _rulesText.fontStyle = FontStyle.Bold;

            var saldoPill = CreateBox(feltGo.transform, "SaldoPill", new Vector2(-250f, 222f), new Vector2(178f, 30f), new Color(0.04f, 0.10f, 0.06f, 0.90f), 10);
            saldoPill.AddComponent<Outline>().effectColor = new Color(0.36f, 0.88f, 0.48f, 0.75f);
            _balanceText = CreateText(saldoPill.transform, "Balance", Format(Loc("blackjack_balance", "SALDO: ${0}"), 0), Vector2.zero, new Vector2(170f, 26f), 13, _activeFont, new Color(0.46f, 1f, 0.62f, 1f));
            _balanceText.fontStyle = FontStyle.Bold;

            // Shoe / Mazo in top-right corner
            BuildShoe(feltGo.transform, new Vector2(280f, 166f));

            // Dealer zone
            _dealerLabelText = CreateText(feltGo.transform, "DealerLabel", Loc("blackjack_dealer", "CROUPIER"), new Vector2(-248f, 150f), new Vector2(120f, 20f), 12, _activeFont, new Color(0.92f, 0.88f, 0.72f, 0.92f));
            _dealerLabelText.fontStyle = FontStyle.Bold;
            var dealerBadge = CreateBox(feltGo.transform, "DealerScoreBadge", new Vector2(-248f, 122f), new Vector2(88f, 28f), new Color(0.06f, 0.12f, 0.08f, 0.92f), 12);
            _dealerScoreOutline = dealerBadge.AddComponent<Outline>();
            _dealerScoreOutline.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.60f);
            _dealerScoreText = CreateText(dealerBadge.transform, "DealerScore", "-", Vector2.zero, new Vector2(82f, 26f), 14, _activeFont, Color.white);
            _dealerScoreText.fontStyle = FontStyle.Bold;

            var dealerHandGo = new GameObject("DealerHand", typeof(RectTransform));
            dealerHandGo.layer = feltGo.layer;
            dealerHandGo.transform.SetParent(feltGo.transform, false);
            _dealerHandRoot = dealerHandGo.GetComponent<RectTransform>();
            SetCentered(_dealerHandRoot, new Vector2(18f, 122f), new Vector2(400f, 122f));

            // Center betting circle (Pot) + Result Banner
            var potCircle = new GameObject("BetCircle", typeof(RectTransform));
            potCircle.layer = feltGo.layer;
            potCircle.transform.SetParent(feltGo.transform, false);
            SetCentered(potCircle.GetComponent<RectTransform>(), new Vector2(-248f, 18f), new Vector2(82f, 82f));
            var ringImg = potCircle.AddComponent<Image>();
            ringImg.sprite = ProceduralUiSprites.GetCircle();
            ringImg.color = new Color(0.95f, 0.82f, 0.34f, 0.16f);
            ringImg.raycastTarget = false;
            var potRingOut = potCircle.AddComponent<Outline>();
            potRingOut.effectColor = new Color(0.95f, 0.80f, 0.30f, 0.55f);
            potRingOut.effectDistance = new Vector2(2f, -2f);

            var potChipGo = new GameObject("PotChip", typeof(RectTransform));
            potChipGo.layer = feltGo.layer;
            potChipGo.transform.SetParent(potCircle.transform, false);
            SetCentered(potChipGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(62f, 62f));
            _potChipImage = potChipGo.AddComponent<Image>();
            _potChipImage.sprite = CasinoUiSprites.GetChipSprite(BetChipColors[1]);
            _potChipImage.raycastTarget = false;
            _potText = CreateText(potChipGo.transform, "PotText", "", Vector2.zero, new Vector2(56f, 24f), 13, _activeFont, Color.white);
            _potText.fontStyle = FontStyle.Bold;
            _potText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            potChipGo.SetActive(false);

            var banner = CreateBox(feltGo.transform, "ResultBanner", new Vector2(18f, 20f), new Vector2(436f, 34f), new Color(0.04f, 0.11f, 0.07f, 0.88f), 10);
            banner.AddComponent<Outline>().effectColor = new Color(0.88f, 0.72f, 0.28f, 0.45f);
            _resultText = CreateText(banner.transform, "Result", Loc("blackjack_pick_chip", "Elegi una ficha para apostar"), Vector2.zero, new Vector2(422f, 30f), 14, _activeFont, new Color(0.95f, 0.86f, 0.58f, 1f));
            _resultText.fontStyle = FontStyle.Bold;

            // Player zone
            _playerLabelText = CreateText(feltGo.transform, "PlayerLabel", Loc("blackjack_player", "VOS"), new Vector2(-248f, -54f), new Vector2(120f, 20f), 12, _activeFont, new Color(0.92f, 0.88f, 0.72f, 0.92f));
            _playerLabelText.fontStyle = FontStyle.Bold;
            var playerBadge = CreateBox(feltGo.transform, "PlayerScoreBadge", new Vector2(-248f, -82f), new Vector2(88f, 28f), new Color(0.06f, 0.12f, 0.08f, 0.92f), 12);
            _playerScoreOutline = playerBadge.AddComponent<Outline>();
            _playerScoreOutline.effectColor = new Color(0.36f, 0.88f, 0.54f, 0.75f);
            _playerScoreText = CreateText(playerBadge.transform, "PlayerScore", "-", Vector2.zero, new Vector2(82f, 26f), 14, _activeFont, Color.white);
            _playerScoreText.fontStyle = FontStyle.Bold;

            var playerHandGo = new GameObject("PlayerHand", typeof(RectTransform));
            playerHandGo.layer = feltGo.layer;
            playerHandGo.transform.SetParent(feltGo.transform, false);
            _playerHandRoot = playerHandGo.GetComponent<RectTransform>();
            SetCentered(_playerHandRoot, new Vector2(18f, -74f), new Vector2(400f, 122f));

            // Bet chip tray
            _betText = CreateText(feltGo.transform, "Bet", Format(Loc("blackjack_selected_bet", "Apuesta elegida: ${0}"), 25), new Vector2(-260f, -120f), new Vector2(144f, 20f), 10, _activeFont, new Color(0.88f, 0.92f, 0.80f, 0.9f));

            for (int i = 0; i < BetAmounts.Length; i++)
            {
                int amt = BetAmounts[i];
                float x = -225f + i * 74f;
                var ringGo = new GameObject("Bet" + amt, typeof(RectTransform));
                ringGo.layer = feltGo.layer;
                ringGo.transform.SetParent(feltGo.transform, false);
                SetCentered(ringGo.GetComponent<RectTransform>(), new Vector2(x, -172f), new Vector2(54f, 54f));
                var hl = ringGo.AddComponent<Image>();
                hl.sprite = ProceduralUiSprites.GetCircle();
                hl.color = new Color(1f, 1f, 1f, 0.08f);

                var faceGo = new GameObject("ChipFace", typeof(RectTransform));
                faceGo.layer = feltGo.layer;
                faceGo.transform.SetParent(ringGo.transform, false);
                SetCentered(faceGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(46f, 46f));
                var faceImg = faceGo.AddComponent<Image>();
                faceImg.sprite = CasinoUiSprites.GetChipSprite(BetChipColors[i]);
                var btn = faceGo.AddComponent<Button>();
                btn.targetGraphic = faceImg;
                btn.onClick.AddListener(() => StartBet(amt));

                var lbl = CreateText(faceGo.transform, "Label", "$" + amt, Vector2.zero, new Vector2(44f, 22f), 11, _activeFont, Color.white);
                lbl.fontStyle = FontStyle.Bold;
                lbl.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);

                _betButtons.Add(new BetChipButton { Amount = amt, Button = btn, Highlight = hl });
            }

            // ALL-IN chip button
            var allGo = CreateBox(feltGo.transform, "BetAll", new Vector2(182f, -172f), new Vector2(96f, 42f), new Color(0.68f, 0.48f, 0.08f, 1f), 12);
            _allInHighlight = allGo.AddComponent<Outline>();
            _allInHighlight.effectColor = new Color(1f, 0.88f, 0.25f, 0.65f);
            _allInButton = allGo.AddComponent<Button>();
            _allInButton.targetGraphic = allGo.GetComponent<Image>();
            _allInButton.onClick.AddListener(BetAll);
            _allInLabelText = CreateText(allGo.transform, "Label", Loc("blackjack_all_in", "TODO"), Vector2.zero, new Vector2(90f, 36f), 14, _activeFont, new Color(1f, 0.96f, 0.80f, 1f));
            _allInLabelText.fontStyle = FontStyle.Bold;

            // Action bar buttons
            _hitButton = CreateActionButton(feltGo.transform, "Hit", Loc("blackjack_hit", "PEDIR"), new Vector2(-216f, -224f), new Vector2(132f, 38f), new Color(0.16f, 0.58f, 0.28f, 1f), () => Hit());
            _standButton = CreateActionButton(feltGo.transform, "Stand", Loc("blackjack_stand", "PLANTARSE"), new Vector2(-72f, -224f), new Vector2(132f, 38f), new Color(0.76f, 0.48f, 0.12f, 1f), () => Stand());
            _doubleButton = CreateActionButton(feltGo.transform, "Double", Loc("blackjack_double", "DOBLAR"), new Vector2(72f, -224f), new Vector2(132f, 38f), new Color(0.18f, 0.40f, 0.72f, 1f), () => TryDouble());
            _closeButton = CreateActionButton(feltGo.transform, "Close", Loc("blackjack_exit", "SALIR"), new Vector2(216f, -224f), new Vector2(132f, 38f), new Color(0.46f, 0.14f, 0.18f, 1f), Close);
        }

        private void BuildShoe(Transform parent, Vector2 pos)
        {
            var tray = CreateBox(parent, "ShoeTray", pos, new Vector2(84f, 108f), new Color(0.12f, 0.08f, 0.05f, 0.88f), 10);
            tray.AddComponent<Outline>().effectColor = new Color(0.76f, 0.58f, 0.26f, 0.72f);
            _shoeAnchor = tray.GetComponent<RectTransform>();

            Sprite back = CasinoUiSprites.GetCardBackSprite();
            for (int i = 0; i < 4; i++)
            {
                var c = new GameObject("DeckCard_" + i, typeof(RectTransform));
                c.layer = parent.gameObject.layer;
                c.transform.SetParent(tray.transform, false);
                SetCentered(c.GetComponent<RectTransform>(), new Vector2(-4f + i * 2.5f, -4f + i * 2.5f), new Vector2(60f, 84f));
                var img = c.AddComponent<Image>();
                img.sprite = back;
                img.type = Image.Type.Sliced;
                img.raycastTarget = false;
            }
            _shoeLabelText = CreateText(tray.transform, "ShoeLabel", Loc("blackjack_shoe", "MAZO"), new Vector2(0f, -62f), new Vector2(76f, 16f), 10, _activeFont, new Color(0.92f, 0.84f, 0.62f, 0.8f));
            _shoeLabelText.fontStyle = FontStyle.Bold;
        }

        private void RefreshStaticLabels()
        {
            if (_titleText != null) _titleText.text = Loc("blackjack_title", "BLACKJACK — GARITO");
            if (_rulesText != null) _rulesText.text = Loc("blackjack_rules", "BLACKJACK PAGA 3:2  •  CROUPIER PIDE HASTA 17");
            if (_dealerLabelText != null) _dealerLabelText.text = Loc("blackjack_dealer", "CROUPIER");
            if (_playerLabelText != null) _playerLabelText.text = Loc("blackjack_player", "VOS");
            if (_allInLabelText != null) _allInLabelText.text = Loc("blackjack_all_in", "TODO");
            if (_shoeLabelText != null) _shoeLabelText.text = Loc("blackjack_shoe", "MAZO");
            SetButtonLabel(_hitButton, "blackjack_hit", "PEDIR");
            SetButtonLabel(_standButton, "blackjack_stand", "PLANTARSE");
            SetButtonLabel(_doubleButton, "blackjack_double", "DOBLAR");
            SetButtonLabel(_closeButton, "blackjack_exit", "SALIR");
        }

        private void SetButtonLabel(Button button, string key, string fallback)
        {
            if (button == null) return;
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null) text.text = Loc(key, fallback);
        }

        private GameObject CreateModalBackdrop()
        {
            var go = new GameObject("BlackjackModalBackdrop", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.55f);
            img.raycastTarget = true;
            go.SetActive(false);
            return go;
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

        private Button CreateActionButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, System.Action onClick)
        {
            var go = CreateBox(parent, name, pos, size, bgColor, 10);
            go.AddComponent<Outline>().effectColor = new Color(1f, 0.88f, 0.45f, 0.50f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var txt = CreateText(go.transform, "Label", label, Vector2.zero, size, 13, _activeFont, Color.white);
            txt.fontStyle = FontStyle.Bold;
            return btn;
        }

        private GameObject CreateBox(Transform parent, string name, Vector2 pos, Vector2 size, Color color, int radius)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            SetCentered(go.GetComponent<RectTransform>(), pos, size);
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetRoundedRect(radius);
            img.type = Image.Type.Sliced;
            img.color = color;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, Vector2 pos, Vector2 size, int fontSize, Font font, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            SetCentered(go.GetComponent<RectTransform>(), pos, size);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static void SetCentered(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void SetStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private sealed class CardView
        {
            public GameObject Root;
            public RectTransform Rect;
            public GameObject Front;
            public GameObject Back;
            public PlayingCard Card;
            public bool IsFaceDown;

            public Vector2 TargetPos;
            public float TargetRot;

            private bool _flying;
            private float _flyDelay;
            private float _flyTime;
            private Vector2 _startPos;

            private bool _flipping;
            private float _flipTime;
            private bool _flipTargetFaceDown;
            private bool _flipSwapped;

            public void SetFaceDownImmediate(bool faceDown)
            {
                IsFaceDown = faceDown;
                _flipping = false;
                if (Front != null) Front.SetActive(!faceDown);
                if (Back != null) Back.SetActive(faceDown);
                if (Rect != null) Rect.localScale = new Vector3(1f, Rect.localScale.y, 1f);
            }

            public void StartFlyIn(Vector2 startLocalPos, float delay)
            {
                _flying = true;
                _flyDelay = delay;
                _flyTime = 0f;
                _startPos = startLocalPos;
                Rect.anchoredPosition = startLocalPos;
                Rect.localRotation = Quaternion.Euler(0f, 0f, -24f);
                Rect.localScale = new Vector3(0.66f, 0.66f, 1f);
            }

            public void StartFlip(bool targetFaceDown)
            {
                IsFaceDown = targetFaceDown;
                _flipping = true;
                _flipTime = 0f;
                _flipTargetFaceDown = targetFaceDown;
                _flipSwapped = false;
            }

            public void Tick(float dt)
            {
                if (Rect == null) return;

                float scaleX = 1f;
                float scaleY = 1f;

                if (_flying)
                {
                    if (_flyDelay > 0f)
                    {
                        _flyDelay -= dt;
                        return;
                    }
                    _flyTime += dt;
                    float t = Mathf.Clamp01(_flyTime / FlyDuration);
                    float ease = 1f - Mathf.Pow(1f - t, 3f); // cubic-out
                    Rect.anchoredPosition = Vector2.LerpUnclamped(_startPos, TargetPos, ease);
                    float rot = Mathf.Lerp(-24f, TargetRot, ease);
                    Rect.localRotation = Quaternion.Euler(0f, 0f, rot);
                    scaleX = scaleY = Mathf.Lerp(0.66f, 1f, ease);
                    if (t >= 1f) _flying = false;
                }
                else
                {
                    // Smooth fan re-centering when hand grows
                    Rect.anchoredPosition = Vector2.Lerp(Rect.anchoredPosition, TargetPos, Mathf.Clamp01(dt * 12f));
                    Rect.localRotation = Quaternion.Lerp(Rect.localRotation, Quaternion.Euler(0f, 0f, TargetRot), Mathf.Clamp01(dt * 12f));
                }

                if (_flipping)
                {
                    _flipTime += dt;
                    float t = Mathf.Clamp01(_flipTime / FlipDuration);
                    if (t >= 0.5f && !_flipSwapped)
                    {
                        _flipSwapped = true;
                        if (Front != null) Front.SetActive(!_flipTargetFaceDown);
                        if (Back != null) Back.SetActive(_flipTargetFaceDown);
                    }
                    float flipScaleX = Mathf.Abs(Mathf.Cos(t * Mathf.PI));
                    scaleX *= Mathf.Max(0.02f, flipScaleX);
                    if (t >= 1f)
                    {
                        _flipping = false;
                        scaleX = 1f;
                    }
                }

                Rect.localScale = new Vector3(scaleX, scaleY, 1f);
            }
        }

        private struct BetChipButton
        {
            public int Amount;
            public Button Button;
            public Image Highlight;
        }
    }
}
