using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Localization;
using Cuidacoches.Data.Gambling;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Gabinete visual animado de Tragaperras del Garito: marquesina LED, 3 rodillos con RectMask2D,
    /// parada escalonada con rebote elástico, palanca lateral animada y fichas de apuesta.
    /// </summary>
    public class SlotMachinePanelUI : MonoBehaviour, ISlotsPanelHost
    {
        private const int ReelCountValue = 3;
        private const int StripCellCount = 5;
        private const int CenterCellIndex = 2;
        private const float CellHeight = 86f;
        private const float SpinScrollSpeed = 1220f;
        private const float BounceDuration = 0.22f;
        private const float LeverAnimDuration = 0.62f;
        private const float LeverShaftBaseHeight = 108f;
        private const float LeverKnobRestY = 114f;

        private static readonly float[] ReelStopTimes = { 0.55f, 0.90f, 1.25f };
        private static readonly int[] BetValues = { 5, 10, 25, 50 };
        private static readonly Color[] BetChipColors =
        {
            new Color(0.22f, 0.52f, 0.82f, 1f), // $5 azul
            new Color(0.80f, 0.22f, 0.20f, 1f), // $10 rojo
            new Color(0.18f, 0.62f, 0.30f, 1f), // $25 verde
            new Color(0.20f, 0.20f, 0.24f, 1f)  // $50 negro
        };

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

        // Animation state
        private bool _isSpinning;
        private float _spinElapsed;
        private float _uiClock;
        private float _winFlashTimer;
        private float _leverTimer = -1f;
        private SlotSpinResult _pendingResult;
        private bool _hasLastResult;
        private SlotSpinResult _lastResult;
        private int _displayBalancePrePayout;
        private readonly bool[] _reelStopped = new bool[ReelCountValue];
        private readonly float[] _reelBounceTimer = new float[ReelCountValue];
        private readonly float[] _reelScrollOffset = new float[ReelCountValue];
        private readonly SlotSymbol[][] _reelSymbols = new SlotSymbol[ReelCountValue][];
        private readonly System.Random _visualRng = new System.Random(1337);

        // UI references
        private RectTransform _panelRoot;
        private GameObject _backdropRoot;
        private Text _titleText;
        private Text _paytableText;
        private Text _jackpotPillText;
        private Text _spinLabelText;
        private Text _closeLabelText;
        private LocaleService _boundLocale;
        private Text _balanceText;
        private Text _resultText;
        private RectTransform _resultRect;
        private Text _betText;
        private Button _spinButton;
        private Image _spinButtonBg;
        private RectTransform _leverPivot;
        private RectTransform _leverShaft;
        private RectTransform _leverKnob;
        private Button _leverButton;
        private readonly List<Image> _marqueeBulbs = new List<Image>();
        private readonly ReelView[] _reels = new ReelView[ReelCountValue];
        private readonly List<BetChipView> _betButtons = new List<BetChipView>();

        public bool IsOpen => _isOpen;
        public int CurrentBet => _bet;
        public bool IsSpinning => _isSpinning;
        public int ReelCount => ReelCountValue;

        public Image GetReelSymbolImage(int reelIndex)
        {
            EnsureBuilt();
            if (reelIndex < 0 || reelIndex >= ReelCountValue) return null;
            var reel = _reels[reelIndex];
            if (reel == null || reel.Cells == null || reel.Cells.Length <= CenterCellIndex) return null;
            return reel.Cells[CenterCellIndex].Icon;
        }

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
            if (_isOpen) Close();
            if (ReferenceEquals(GamblingPanelRegistry.SlotsHost, this))
            {
                GamblingPanelRegistry.SlotsHost = null;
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
            if (ReferenceEquals(_boundLocale, target)) return;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = target;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            if (_isOpen) RefreshUi(_hasLastResult ? _lastResult : (SlotSpinResult?)null);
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
            BindLocale();
            ResolveDependencies();
            if (_engine == null) _engine = new SlotMachineEngine(config);
            _isOpen = true;
            _isSpinning = false;
            _winFlashTimer = 0f;
            _leverTimer = -1f;
            if (_leverPivot != null)
            {
                _leverPivot.localScale = Vector3.one;
                _leverPivot.localRotation = Quaternion.identity;
            }
            if (_leverShaft != null) _leverShaft.localScale = Vector3.one;
            if (_leverKnob != null)
            {
                _leverKnob.anchoredPosition = new Vector2(0f, LeverKnobRestY);
                _leverKnob.localScale = Vector3.one;
            }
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
            RefreshUi(_hasLastResult ? _lastResult : (SlotSpinResult?)null);
        }

        public void Close()
        {
            if (!_isOpen) return;
            if (_isSpinning)
            {
                FinishSpinVisualsImmediate();
            }
            _winFlashTimer = 0f;
            if (_resultRect != null) _resultRect.localScale = Vector3.one;
            for (int i = 0; i < ReelCountValue; i++) SetReelFrameColor(i, DefaultReelFrameColor);
            _isOpen = false;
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

        public bool SetBet(int bet)
        {
            if (_isSpinning || _engine == null) return false;
            if (bet < _engine.MinBet || bet > _engine.MaxBet) return false;
            _bet = bet;
            RefreshUi(_hasLastResult ? _lastResult : (SlotSpinResult?)null);
            return true;
        }

        public bool Spin()
        {
            if (!_isOpen || _isSpinning || _engine == null || _wallet == null) return false;
            int balanceBefore = _wallet.Balance;
            var result = _engine.TrySpin(_bet, _wallet);
            if (!result.Success)
            {
                RefreshUi(_hasLastResult ? _lastResult : (SlotSpinResult?)null);
                if (_resultText != null)
                {
                    _resultText.text = balanceBefore < _bet
                        ? Loc("slots_insufficient_funds", "Saldo insuficiente")
                        : Loc("slots_invalid_bet", "Apuesta invalida");
                    _resultText.color = new Color(1f, 0.42f, 0.35f, 1f);
                }
                return false;
            }

            _pendingResult = result;
            _lastResult = result;
            _hasLastResult = true;

            if (!Application.isPlaying)
            {
                FinishSpinVisualsImmediate();
                if (_raid != null) _raid.NotifyRoundPlayed();
                return true;
            }

            // Start animated spin
            _displayBalancePrePayout = Mathf.Max(0, balanceBefore - result.Bet);
            _isSpinning = true;
            _spinElapsed = 0f;
            _winFlashTimer = 0f;
            _leverTimer = 0f;
            for (int i = 0; i < ReelCountValue; i++)
            {
                _reelStopped[i] = false;
                _reelBounceTimer[i] = -1f;
                _reelScrollOffset[i] = 0f;
                SetReelFrameColor(i, DefaultReelFrameColor);
                SetReelWinTint(i, false, false);
            }
            SetSpinControlsInteractable(false);
            UpdateBalanceText(_displayBalancePrePayout);
            if (_resultText != null)
            {
                _resultText.text = Loc("slots_spinning", "GIRANDO...");
                _resultText.color = new Color(1f, 0.88f, 0.40f, 1f);
            }
            if (_resultRect != null) _resultRect.localScale = Vector3.one;

            if (_raid != null) _raid.NotifyRoundPlayed();
            return true;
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

            UpdateMarqueeLights();
            UpdateLever(dt);

            if (_isSpinning)
            {
                UpdateSpinAnimation(dt);
            }
            else if (_winFlashTimer > 0f)
            {
                _winFlashTimer = Mathf.Max(0f, _winFlashTimer - dt);
                UpdateWinCelebration();
            }
        }

        private void UpdateSpinAnimation(float dt)
        {
            _spinElapsed += dt;
            bool allSettled = true;

            for (int i = 0; i < ReelCountValue; i++)
            {
                var reel = _reels[i];
                if (reel == null) continue;

                if (!_reelStopped[i])
                {
                    allSettled = false;
                    if (_spinElapsed >= ReelStopTimes[i])
                    {
                        _reelStopped[i] = true;
                        _reelBounceTimer[i] = 0f;
                        _reelScrollOffset[i] = 0f;
                        ApplyStopSymbolToReel(i, GetResultSymbol(i));
                        SetReelFrameColor(i, new Color(1f, 0.82f, 0.30f, 0.9f));
                    }
                    else
                    {
                        // Scroll strip downward and cycle symbols seamlessly
                        _reelScrollOffset[i] += SpinScrollSpeed * dt;
                        while (_reelScrollOffset[i] >= CellHeight)
                        {
                            _reelScrollOffset[i] -= CellHeight;
                            ShiftReelSymbolsDown(i);
                        }
                        reel.Strip.anchoredPosition = new Vector2(0f, -_reelScrollOffset[i]);
                    }
                }
                else if (_reelBounceTimer[i] >= 0f)
                {
                    _reelBounceTimer[i] += dt;
                    float t = _reelBounceTimer[i] / BounceDuration;
                    if (t >= 1f)
                    {
                        _reelBounceTimer[i] = -1f;
                        reel.Strip.anchoredPosition = Vector2.zero;
                        SetReelFrameColor(i, DefaultReelFrameColor);
                    }
                    else
                    {
                        allSettled = false;
                        // Damped elastic settle overshoot (downward then snap back to 0)
                        float overshoot = Mathf.Sin(t * Mathf.PI * 2.2f) * (1f - t) * 26f;
                        reel.Strip.anchoredPosition = new Vector2(0f, -overshoot);
                    }
                }
            }

            if (allSettled)
            {
                FinishSpinVisualsImmediate();
            }
        }

        private void FinishSpinVisualsImmediate()
        {
            _isSpinning = false;
            for (int i = 0; i < ReelCountValue; i++)
            {
                _reelStopped[i] = true;
                _reelBounceTimer[i] = -1f;
                _reelScrollOffset[i] = 0f;
                if (_reels[i] != null && _reels[i].Strip != null)
                {
                    _reels[i].Strip.anchoredPosition = Vector2.zero;
                }
                if (_hasLastResult)
                {
                    ApplyStopSymbolToReel(i, GetResultSymbol(i));
                }
            }

            SetSpinControlsInteractable(true);
            RefreshUi(_hasLastResult ? _lastResult : (SlotSpinResult?)null);
            if (_hasLastResult && _lastResult.Payout > 0)
            {
                _winFlashTimer = _lastResult.IsJackpot ? 3.0f : 1.8f;
                UpdateWinCelebration();
            }
        }

        private void UpdateWinCelebration()
        {
            bool won = _hasLastResult && _lastResult.Payout > 0;
            bool jackpot = won && _lastResult.IsJackpot;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_uiClock * (jackpot ? 16f : 10f));

            if (_winFlashTimer <= 0f || !won)
            {
                for (int i = 0; i < ReelCountValue; i++)
                {
                    SetReelFrameColor(i, DefaultReelFrameColor);
                    SetReelWinTint(i, false, false);
                }
                if (_resultRect != null) _resultRect.localScale = Vector3.one;
                return;
            }

            bool[] winners = GetWinningReelMask(_lastResult);
            Color winCol = jackpot
                ? Color.Lerp(new Color(1f, 0.82f, 0.18f, 1f), new Color(1f, 0.28f, 0.18f, 1f), pulse)
                : Color.Lerp(new Color(0.28f, 0.95f, 0.52f, 1f), new Color(1f, 0.92f, 0.35f, 1f), pulse);

            for (int i = 0; i < ReelCountValue; i++)
            {
                SetReelFrameColor(i, winners[i] ? winCol : DefaultReelFrameColor);
                SetReelWinTint(i, winners[i], jackpot);
            }

            if (_resultRect != null)
            {
                float s = 1f + pulse * (jackpot ? 0.10f : 0.055f);
                _resultRect.localScale = new Vector3(s, s, 1f);
            }
        }

        private void UpdateLever(float dt)
        {
            if (_leverPivot == null || _leverTimer < 0f) return;
            _leverTimer += dt;
            float t = _leverTimer / LeverAnimDuration;
            if (t >= 1f)
            {
                _leverTimer = -1f;
                _leverPivot.localScale = Vector3.one;
                _leverPivot.localRotation = Quaternion.identity;
                if (_leverShaft != null) _leverShaft.localScale = Vector3.one;
                if (_leverKnob != null)
                {
                    _leverKnob.anchoredPosition = new Vector2(0f, LeverKnobRestY);
                    _leverKnob.localScale = Vector3.one;
                }
                return;
            }

            // Pull down quickly then spring back with slight overshoot
            float pull;
            if (t < 0.28f)
            {
                float p = t / 0.28f;
                pull = p * p;
            }
            else
            {
                float r = (t - 0.28f) / 0.72f;
                pull = Mathf.Cos(r * Mathf.PI * 1.5f) * (1f - r);
            }

            float shaftScaleY = Mathf.Lerp(1f, -0.45f, Mathf.Clamp(pull, -0.15f, 1f));
            if (_leverShaft != null)
            {
                _leverShaft.localScale = new Vector3(1f, shaftScaleY, 1f);
            }
            if (_leverKnob != null)
            {
                float knobY = shaftScaleY * LeverShaftBaseHeight + 6f;
                _leverKnob.anchoredPosition = new Vector2(0f, knobY);
                _leverKnob.localScale = Vector3.one;
            }
            _leverPivot.localScale = Vector3.one;
            _leverPivot.localRotation = Quaternion.Euler(0f, 0f, pull * -8f);
        }

        private void UpdateMarqueeLights()
        {
            int count = _marqueeBulbs.Count;
            if (count == 0) return;

            bool isWinFlash = !_isSpinning && _winFlashTimer > 0f && _hasLastResult && _lastResult.Payout > 0;
            bool isJackpot = isWinFlash && _lastResult.IsJackpot;

            for (int i = 0; i < count; i++)
            {
                var bulb = _marqueeBulbs[i];
                if (bulb == null) continue;

                if (isWinFlash)
                {
                    bool on = ((Mathf.FloorToInt(_uiClock * (isJackpot ? 14f : 8f)) + i) % 2) == 0;
                    bulb.color = on
                        ? (isJackpot ? new Color(1f, 0.92f, 0.28f, 1f) : new Color(0.35f, 1f, 0.58f, 1f))
                        : new Color(0.95f, 0.28f, 0.22f, 0.55f);
                }
                else if (_isSpinning)
                {
                    int head = Mathf.FloorToInt(_uiClock * 18f) % count;
                    int dist = (i - head + count) % count;
                    float glow = dist < 4 ? 1f - dist * 0.25f : 0.18f;
                    bulb.color = Color.Lerp(new Color(0.40f, 0.15f, 0.10f, 0.4f), new Color(1f, 0.85f, 0.25f, 1f), glow);
                }
                else
                {
                    float wave = 0.5f + 0.5f * Mathf.Sin(_uiClock * 3.2f + i * 0.55f);
                    bulb.color = Color.Lerp(new Color(0.75f, 0.35f, 0.12f, 0.55f), new Color(1f, 0.88f, 0.38f, 1f), wave);
                }
            }
        }

        private void RefreshUi(SlotSpinResult? lastResult = null)
        {
            if (!_built) return;

            RefreshStaticLabels();
            UpdateBalanceText(_wallet != null ? _wallet.Balance : 0);
            if (_betText != null) _betText.text = Format(Loc("slots_bet", "APUESTA: ${0}"), _bet);

            for (int i = 0; i < _betButtons.Count; i++)
            {
                var bv = _betButtons[i];
                bool selected = bv.Amount == _bet;
                bv.Highlight.color = selected
                    ? new Color(1f, 0.86f, 0.22f, 1f)
                    : new Color(1f, 1f, 1f, 0.10f);
                bv.Button.interactable = !_isSpinning;
            }

            SetSpinControlsInteractable(!_isSpinning);

            if (lastResult.HasValue && lastResult.Value.Symbols != null && lastResult.Value.Symbols.Length >= ReelCountValue)
            {
                var r = lastResult.Value;
                bool[] winners = GetWinningReelMask(r);
                for (int i = 0; i < ReelCountValue; i++)
                {
                    ApplyStopSymbolToReel(i, r.Symbols[i]);
                    SetReelWinTint(i, r.Payout > 0 && winners[i], r.IsJackpot);
                    if (!_isSpinning) SetReelFrameColor(i, DefaultReelFrameColor);
                }

                if (_resultText != null)
                {
                    if (r.IsJackpot)
                    {
                        _resultText.text = Format(Loc("slots_jackpot", "JACKPOT 777 CROTO! +${0}"), r.Payout);
                        _resultText.color = new Color(1f, 0.88f, 0.22f, 1f);
                    }
                    else if (r.Payout > 0)
                    {
                        _resultText.text = Format(Loc("slots_win", "GANASTE ${0} (x{1})"), r.Payout, r.Multiplier.ToString("0.##"));
                        _resultText.color = new Color(0.38f, 0.98f, 0.56f, 1f);
                    }
                    else
                    {
                        _resultText.text = Loc("slots_lose", "Sin suerte — proba de nuevo");
                        _resultText.color = new Color(0.95f, 0.70f, 0.40f, 1f);
                    }
                }
            }
            else
            {
                for (int i = 0; i < ReelCountValue; i++)
                {
                    SetReelWinTint(i, false, false);
                    SetReelFrameColor(i, DefaultReelFrameColor);
                }
                if (_resultText != null)
                {
                    _resultText.text = Loc("slots_pick_bet", "Elegi apuesta y tira la palanca");
                    _resultText.color = new Color(1f, 0.84f, 0.42f, 1f);
                }
            }
        }

        private void UpdateBalanceText(int amount)
        {
            if (_balanceText != null) _balanceText.text = Format(Loc("slots_balance", "SALDO: ${0}"), amount);
        }

        private void SetSpinControlsInteractable(bool interactable)
        {
            if (_spinButton != null) _spinButton.interactable = interactable;
            if (_leverButton != null) _leverButton.interactable = interactable;
            if (_spinButtonBg != null)
            {
                _spinButtonBg.color = interactable
                    ? new Color(0.84f, 0.22f, 0.16f, 1f)
                    : new Color(0.36f, 0.22f, 0.22f, 0.75f);
            }
            for (int i = 0; i < _betButtons.Count; i++)
            {
                if (_betButtons[i].Button != null) _betButtons[i].Button.interactable = interactable;
            }
        }

        private SlotSymbol GetResultSymbol(int reelIndex)
        {
            if (_pendingResult.Symbols != null && reelIndex < _pendingResult.Symbols.Length)
                return _pendingResult.Symbols[reelIndex];
            if (_lastResult.Symbols != null && reelIndex < _lastResult.Symbols.Length)
                return _lastResult.Symbols[reelIndex];
            return SlotSymbol.Limon;
        }

        private static bool[] GetWinningReelMask(SlotSpinResult r)
        {
            var mask = new bool[ReelCountValue];
            if (r.Payout <= 0 || r.Symbols == null || r.Symbols.Length < 3) return mask;
            if (r.Symbols[0] == r.Symbols[1] && r.Symbols[1] == r.Symbols[2])
            {
                mask[0] = mask[1] = mask[2] = true;
            }
            else if (r.Symbols[0] == r.Symbols[1]) { mask[0] = mask[1] = true; }
            else if (r.Symbols[0] == r.Symbols[2]) { mask[0] = mask[2] = true; }
            else if (r.Symbols[1] == r.Symbols[2]) { mask[1] = mask[2] = true; }
            return mask;
        }

        private void ApplyStopSymbolToReel(int reelIndex, SlotSymbol centerSymbol)
        {
            var arr = _reelSymbols[reelIndex];
            if (arr == null) return;
            for (int c = 0; c < StripCellCount; c++)
            {
                SlotSymbol sym = c == CenterCellIndex
                    ? centerSymbol
                    : (SlotSymbol)(((int)centerSymbol + (c - CenterCellIndex) + 7) % 7);
                arr[c] = sym;
                ApplyCellVisual(reelIndex, c, sym);
            }
        }

        private void ShiftReelSymbolsDown(int reelIndex)
        {
            var arr = _reelSymbols[reelIndex];
            for (int c = StripCellCount - 1; c > 0; c--)
            {
                arr[c] = arr[c - 1];
                ApplyCellVisual(reelIndex, c, arr[c]);
            }
            arr[0] = (SlotSymbol)_visualRng.Next(7);
            ApplyCellVisual(reelIndex, 0, arr[0]);
        }

        private void ApplyCellVisual(int reelIndex, int cellIndex, SlotSymbol symbol)
        {
            var reel = _reels[reelIndex];
            if (reel == null || reel.Cells == null || cellIndex >= reel.Cells.Length) return;
            var cell = reel.Cells[cellIndex];
            if (cell.Icon != null)
            {
                cell.Icon.sprite = CasinoUiSprites.GetSlotSymbolSprite(symbol);
                cell.Icon.color = Color.white;
            }
            if (cell.Label != null)
            {
                cell.Label.text = SymbolLabel(symbol);
                cell.Label.color = symbol == SlotSymbol.SevenCroto
                    ? new Color(0.90f, 0.16f, 0.12f, 1f)
                    : new Color(0.20f, 0.16f, 0.12f, 1f);
            }
        }

        private void SetReelFrameColor(int reelIndex, Color col)
        {
            var reel = _reels[reelIndex];
            if (reel != null && reel.FrameOutline != null) reel.FrameOutline.effectColor = col;
        }

        private void SetReelWinTint(int reelIndex, bool highlight, bool jackpot)
        {
            var reel = _reels[reelIndex];
            if (reel == null || reel.WinGlow == null) return;
            reel.WinGlow.color = highlight
                ? (jackpot ? new Color(1f, 0.85f, 0.20f, 0.28f) : new Color(0.26f, 0.96f, 0.50f, 0.22f))
                : new Color(1f, 1f, 1f, 0f);
        }

        private static string SymbolLabel(SlotSymbol symbol)
        {
            switch (symbol)
            {
                case SlotSymbol.Limon: return Loc("slots_symbol_limon", "LIMON");
                case SlotSymbol.Birra: return Loc("slots_symbol_birra", "BIRRA");
                case SlotSymbol.Pucho: return Loc("slots_symbol_pucho", "PUCHO");
                case SlotSymbol.Auto: return Loc("slots_symbol_auto", "AUTO");
                case SlotSymbol.LlaveValet: return Loc("slots_symbol_llave", "LLAVE");
                case SlotSymbol.Billete: return Loc("slots_symbol_billete", "BILLETE");
                default: return Loc("slots_symbol_777", "777");
            }
        }

        private static readonly Color DefaultReelFrameColor = new Color(0.84f, 0.62f, 0.18f, 0.85f);

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _backdropRoot = CreateModalBackdrop();

            // Main Cabinet Root (620x470)
            var panelGo = new GameObject("SlotMachinePanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            _panelRoot = panelGo.GetComponent<RectTransform>();
            SetCentered(_panelRoot, Vector2.zero, new Vector2(620f, 470f));

            var bg = panelGo.AddComponent<Image>();
            bg.sprite = ProceduralUiSprites.GetRoundedRect(22);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.11f, 0.05f, 0.12f, 0.99f);
            var shadow = panelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -10f);
            var neonRim = panelGo.AddComponent<Outline>();
            neonRim.effectColor = new Color(0.95f, 0.68f, 0.18f, 0.95f);
            neonRim.effectDistance = new Vector2(3f, -3f);

            // Inner decorative trim
            var innerTrim = CreateBox(panelGo.transform, "InnerTrim", Vector2.zero, new Vector2(604f, 454f), new Color(0.18f, 0.08f, 0.18f, 0.95f), 18);
            innerTrim.GetComponent<Image>().raycastTarget = false;
            var trimOutline = innerTrim.AddComponent<Outline>();
            trimOutline.effectColor = new Color(0.98f, 0.30f, 0.24f, 0.40f);
            trimOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Build top Marquee with running LED bulbs
            BuildMarquee(panelGo.transform, font);

            // Top Info Strip (Saldo + Jackpot badge)
            var saldoPill = CreateBox(panelGo.transform, "SaldoPill", new Vector2(-170f, 134f), new Vector2(210f, 30f), new Color(0.06f, 0.09f, 0.07f, 0.95f), 10);
            saldoPill.AddComponent<Outline>().effectColor = new Color(0.32f, 0.85f, 0.45f, 0.75f);
            _balanceText = CreateText(saldoPill.transform, "BalanceText", Format(Loc("slots_balance", "SALDO: ${0}"), 0), Vector2.zero, new Vector2(200f, 28f), 14, font, new Color(0.45f, 1f, 0.60f, 1f));
            _balanceText.fontStyle = FontStyle.Bold;

            var jackpotPill = CreateBox(panelGo.transform, "JackpotPill", new Vector2(115f, 134f), new Vector2(230f, 30f), new Color(0.24f, 0.06f, 0.06f, 0.95f), 10);
            jackpotPill.AddComponent<Outline>().effectColor = new Color(1f, 0.80f, 0.18f, 0.95f);
            _jackpotPillText = CreateText(jackpotPill.transform, "JackpotText", Loc("slots_jackpot_pill", "JACKPOT 777  x40"), Vector2.zero, new Vector2(220f, 28f), 13, font, new Color(1f, 0.88f, 0.24f, 1f));
            _jackpotPillText.fontStyle = FontStyle.Bold;

            // Reel Bezel Housing (shifted slightly left so lever sits comfortably on the right)
            const float bezelCenterX = -22f;
            const float bezelCenterY = 12f;
            var bezel = CreateBox(panelGo.transform, "ReelBezel", new Vector2(bezelCenterX, bezelCenterY), new Vector2(442f, 200f), new Color(0.06f, 0.04f, 0.07f, 1f), 14);
            var bezelOutline = bezel.AddComponent<Outline>();
            bezelOutline.effectColor = new Color(0.92f, 0.70f, 0.22f, 0.92f);
            bezelOutline.effectDistance = new Vector2(2f, -2f);

            // Central horizontal Payline behind reel windows so it never crosses out winning symbols
            var payline = CreateBox(bezel.transform, "Payline", Vector2.zero, new Vector2(422f, 4f), new Color(1f, 0.22f, 0.18f, 0.88f), 2);
            payline.GetComponent<Image>().raycastTarget = false;
            var payGlow = payline.AddComponent<Outline>();
            payGlow.effectColor = new Color(1f, 0.84f, 0.20f, 0.85f);
            payGlow.effectDistance = new Vector2(0f, 1f);

            // 3 Independent Reel Windows with RectMask2D
            float[] reelXs = { -134f, 0f, 134f };
            for (int i = 0; i < ReelCountValue; i++)
            {
                BuildReel(bezel.transform, i, new Vector2(reelXs[i], 0f), font);
            }

            CreateText(bezel.transform, "PayArrowL", "►", new Vector2(-209f, 0f), new Vector2(22f, 22f), 16, font, new Color(1f, 0.85f, 0.22f, 1f));
            CreateText(bezel.transform, "PayArrowR", "◄", new Vector2(209f, 0f), new Vector2(22f, 22f), 16, font, new Color(1f, 0.85f, 0.22f, 1f));

            // Mini paytable legend
            _paytableText = CreateText(panelGo.transform, "PaytableHint", Loc("slots_paytable", "2x = 1-1.5x   |   3x = 4-8x   |   BILLETE x15   |   777 x40"),
                new Vector2(bezelCenterX, -101f), new Vector2(460f, 18f), 10, font, new Color(0.84f, 0.78f, 0.68f, 0.85f));

            // Result banner strip
            var banner = CreateBox(panelGo.transform, "ResultBanner", new Vector2(bezelCenterX, -130f), new Vector2(442f, 34f), new Color(0.05f, 0.03f, 0.06f, 0.96f), 10);
            banner.AddComponent<Outline>().effectColor = new Color(0.95f, 0.70f, 0.20f, 0.50f);
            _resultText = CreateText(banner.transform, "Result", Loc("slots_pick_bet", "Elegi apuesta y tira la palanca"), Vector2.zero, new Vector2(428f, 32f), 15, font, new Color(1f, 0.84f, 0.42f, 1f));
            _resultText.fontStyle = FontStyle.Bold;
            _resultRect = _resultText.rectTransform;

            // Animated Side Lever (right side)
            BuildLever(panelGo.transform, new Vector2(252f, 12f));

            // Bottom Controls: Bet chips + SPIN + CLOSE
            _betText = CreateText(panelGo.transform, "Bet", Format(Loc("slots_bet", "APUESTA: ${0}"), 5), new Vector2(-192f, -162f), new Vector2(120f, 18f), 11, font, new Color(0.92f, 0.90f, 0.78f, 1f));
            _betText.fontStyle = FontStyle.Bold;

            for (int i = 0; i < BetValues.Length; i++)
            {
                int amt = BetValues[i];
                float x = -238f + i * 64f;
                var chipGo = new GameObject("Bet" + amt, typeof(RectTransform));
                chipGo.layer = gameObject.layer;
                chipGo.transform.SetParent(panelGo.transform, false);
                SetCentered(chipGo.GetComponent<RectTransform>(), new Vector2(x, -198f), new Vector2(54f, 54f));

                var hl = chipGo.AddComponent<Image>();
                hl.sprite = ProceduralUiSprites.GetCircle();
                hl.color = new Color(1f, 1f, 1f, 0.10f);

                var btnGo = new GameObject("ChipFace", typeof(RectTransform));
                btnGo.layer = gameObject.layer;
                btnGo.transform.SetParent(chipGo.transform, false);
                SetCentered(btnGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(46f, 46f));
                var chipImg = btnGo.AddComponent<Image>();
                chipImg.sprite = CasinoUiSprites.GetChipSprite(BetChipColors[i]);
                var btn = btnGo.AddComponent<Button>();
                btn.targetGraphic = chipImg;
                btn.onClick.AddListener(() => SetBet(amt));

                var lbl = CreateText(btnGo.transform, "Label", "$" + amt, Vector2.zero, new Vector2(42f, 22f), 12, font, Color.white);
                lbl.fontStyle = FontStyle.Bold;
                var txtShadow = lbl.gameObject.AddComponent<Shadow>();
                txtShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                txtShadow.effectDistance = new Vector2(1f, -1f);

                _betButtons.Add(new BetChipView { Amount = amt, Button = btn, Highlight = hl });
            }

            // Big SPIN button
            var spinGo = CreateBox(panelGo.transform, "Spin", new Vector2(96f, -195f), new Vector2(154f, 50f), new Color(0.84f, 0.22f, 0.16f, 1f), 14);
            var spinOutline = spinGo.AddComponent<Outline>();
            spinOutline.effectColor = new Color(1f, 0.84f, 0.24f, 0.95f);
            spinOutline.effectDistance = new Vector2(2f, -2f);
            _spinButtonBg = spinGo.GetComponent<Image>();
            _spinButton = spinGo.AddComponent<Button>();
            _spinButton.targetGraphic = _spinButtonBg;
            _spinButton.onClick.AddListener(() => Spin());
            _spinLabelText = CreateText(spinGo.transform, "Label", Loc("slots_spin_button", "GIRAR"), Vector2.zero, new Vector2(146f, 44f), 20, font, new Color(1f, 0.96f, 0.78f, 1f));
            _spinLabelText.fontStyle = FontStyle.Bold;

            // CLOSE button
            var closeGo = CreateBox(panelGo.transform, "Close", new Vector2(236f, -195f), new Vector2(106f, 44f), new Color(0.24f, 0.14f, 0.24f, 1f), 12);
            closeGo.AddComponent<Outline>().effectColor = new Color(0.75f, 0.62f, 0.45f, 0.65f);
            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.targetGraphic = closeGo.GetComponent<Image>();
            closeBtn.onClick.AddListener(Close);
            _closeLabelText = CreateText(closeGo.transform, "Label", Loc("slots_exit", "SALIR"), Vector2.zero, new Vector2(100f, 38f), 14, font, Color.white);
            _closeLabelText.fontStyle = FontStyle.Bold;

            // Initial pleasant symbols on reels
            SlotSymbol[] initialCenters = { SlotSymbol.SevenCroto, SlotSymbol.Billete, SlotSymbol.Birra };
            for (int i = 0; i < ReelCountValue; i++)
            {
                _reelSymbols[i] = new SlotSymbol[StripCellCount];
                ApplyStopSymbolToReel(i, initialCenters[i]);
            }
        }

        private void BuildMarquee(Transform parent, Font font)
        {
            var marquee = CreateBox(parent, "Marquee", new Vector2(0f, 188f), new Vector2(560f, 62f), new Color(0.20f, 0.04f, 0.09f, 1f), 14);
            var rim = marquee.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 0.76f, 0.20f, 0.95f);
            rim.effectDistance = new Vector2(2f, -2f);

            _titleText = CreateText(marquee.transform, "Title", Loc("slots_title", "TRAGAPERRAS - GARITO 777"), Vector2.zero, new Vector2(490f, 34f), 22, font, new Color(1f, 0.88f, 0.28f, 1f));
            _titleText.fontStyle = FontStyle.Bold;
            var titleShadow = _titleText.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0.65f, 0.08f, 0.08f, 0.95f);
            titleShadow.effectDistance = new Vector2(0f, -2f);

            const int bulbsPerRow = 14;
            Sprite bulbSprite = CasinoUiSprites.GetNeonBulbSprite();
            for (int i = 0; i < bulbsPerRow; i++)
            {
                float x = Mathf.Lerp(-258f, 258f, i / (float)(bulbsPerRow - 1));
                _marqueeBulbs.Add(CreateBulb(marquee.transform, "BulbTop_" + i, new Vector2(x, 24f), bulbSprite));
            }
            for (int i = bulbsPerRow - 1; i >= 0; i--)
            {
                float x = Mathf.Lerp(-258f, 258f, i / (float)(bulbsPerRow - 1));
                _marqueeBulbs.Add(CreateBulb(marquee.transform, "BulbBot_" + i, new Vector2(x, -24f), bulbSprite));
            }
        }

        private Image CreateBulb(Transform parent, string name, Vector2 pos, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            SetCentered(go.GetComponent<RectTransform>(), pos, new Vector2(13f, 13f));
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = new Color(1f, 0.85f, 0.25f, 1f);
            img.raycastTarget = false;
            return img;
        }

        private void BuildReel(Transform parent, int index, Vector2 pos, Font font)
        {
            // Warm cream drum background for high symbol contrast
            var winGo = CreateBox(parent, "ReelWindow_" + index, pos, new Vector2(124f, 180f), new Color(0.95f, 0.92f, 0.84f, 1f), 10);
            var outline = winGo.AddComponent<Outline>();
            outline.effectColor = DefaultReelFrameColor;
            outline.effectDistance = new Vector2(2f, -2f);
            winGo.AddComponent<RectMask2D>();

            // Vertical scrolling strip
            var stripGo = new GameObject("Strip", typeof(RectTransform));
            stripGo.layer = winGo.layer;
            stripGo.transform.SetParent(winGo.transform, false);
            var stripRt = stripGo.GetComponent<RectTransform>();
            SetCentered(stripRt, Vector2.zero, new Vector2(120f, StripCellCount * CellHeight));

            var cells = new ReelCell[StripCellCount];
            for (int c = 0; c < StripCellCount; c++)
            {
                float y = (CenterCellIndex - c) * CellHeight;
                var cellGo = new GameObject("Cell_" + c, typeof(RectTransform));
                cellGo.layer = winGo.layer;
                cellGo.transform.SetParent(stripGo.transform, false);
                SetCentered(cellGo.GetComponent<RectTransform>(), new Vector2(0f, y), new Vector2(114f, CellHeight - 6f));

                var iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.layer = winGo.layer;
                iconGo.transform.SetParent(cellGo.transform, false);
                SetCentered(iconGo.GetComponent<RectTransform>(), new Vector2(0f, 8f), new Vector2(62f, 62f));
                var icon = iconGo.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;

                var lbl = CreateText(cellGo.transform, "Label", "", new Vector2(0f, -29f), new Vector2(106f, 18f), 10, font, new Color(0.20f, 0.16f, 0.12f, 1f));
                lbl.fontStyle = FontStyle.Bold;

                cells[c] = new ReelCell { Icon = icon, Label = lbl };
            }

            // Win highlight overlay inside reel window
            var winOverlay = CreateBox(winGo.transform, "WinGlow", Vector2.zero, new Vector2(124f, 180f), new Color(1f, 1f, 1f, 0f), 10);
            var winImg = winOverlay.GetComponent<Image>();
            winImg.raycastTarget = false;

            // Cylindrical drum shading top & bottom
            var topShadeGo = new GameObject("TopShade", typeof(RectTransform));
            topShadeGo.layer = winGo.layer;
            topShadeGo.transform.SetParent(winGo.transform, false);
            var topRt = topShadeGo.GetComponent<RectTransform>();
            SetCentered(topRt, new Vector2(0f, 68f), new Vector2(124f, 44f));
            var topImg = topShadeGo.AddComponent<Image>();
            topImg.sprite = CasinoUiSprites.GetVerticalGradientSprite();
            topImg.color = new Color(0.06f, 0.04f, 0.05f, 0.62f);
            topImg.raycastTarget = false;

            var botShadeGo = new GameObject("BotShade", typeof(RectTransform));
            botShadeGo.layer = winGo.layer;
            botShadeGo.transform.SetParent(winGo.transform, false);
            var botRt = botShadeGo.GetComponent<RectTransform>();
            SetCentered(botRt, new Vector2(0f, -68f), new Vector2(124f, 44f));
            botRt.localRotation = Quaternion.Euler(0f, 0f, 180f);
            var botImg = botShadeGo.AddComponent<Image>();
            botImg.sprite = CasinoUiSprites.GetVerticalGradientSprite();
            botImg.color = new Color(0.06f, 0.04f, 0.05f, 0.68f);
            botImg.raycastTarget = false;

            _reels[index] = new ReelView
            {
                Strip = stripRt,
                Cells = cells,
                FrameOutline = outline,
                WinGlow = winImg
            };
        }

        private void BuildLever(Transform parent, Vector2 mountPos)
        {
            var baseGo = CreateBox(parent, "LeverMount", mountPos + new Vector2(-2f, -44f), new Vector2(30f, 52f), new Color(0.28f, 0.25f, 0.30f, 1f), 8);
            baseGo.AddComponent<Outline>().effectColor = new Color(0.85f, 0.72f, 0.38f, 0.75f);

            var pivotGo = new GameObject("LeverPivot", typeof(RectTransform));
            pivotGo.layer = parent.gameObject.layer;
            pivotGo.transform.SetParent(parent, false);
            _leverPivot = pivotGo.GetComponent<RectTransform>();
            _leverPivot.anchorMin = new Vector2(0.5f, 0.5f);
            _leverPivot.anchorMax = new Vector2(0.5f, 0.5f);
            _leverPivot.pivot = new Vector2(0.5f, 0f);
            _leverPivot.anchoredPosition = mountPos + new Vector2(0f, -42f);
            _leverPivot.sizeDelta = new Vector2(36f, 128f);

            // Metallic shaft
            var shaft = CreateBox(pivotGo.transform, "Shaft", Vector2.zero, new Vector2(12f, LeverShaftBaseHeight), new Color(0.76f, 0.78f, 0.84f, 1f), 6);
            shaft.GetComponent<Image>().raycastTarget = false;
            shaft.AddComponent<Outline>().effectColor = new Color(0.22f, 0.22f, 0.26f, 0.9f);
            var shaftRt = shaft.GetComponent<RectTransform>();
            shaftRt.anchorMin = new Vector2(0.5f, 0f);
            shaftRt.anchorMax = new Vector2(0.5f, 0f);
            shaftRt.pivot = new Vector2(0.5f, 0f);
            shaftRt.anchoredPosition = Vector2.zero;
            _leverShaft = shaftRt;

            // Glossy red spherical knob (also clickable to spin!)
            var knobGo = new GameObject("LeverKnob", typeof(RectTransform));
            knobGo.layer = parent.gameObject.layer;
            knobGo.transform.SetParent(pivotGo.transform, false);
            var knobRt = knobGo.GetComponent<RectTransform>();
            knobRt.anchorMin = new Vector2(0.5f, 0f);
            knobRt.anchorMax = new Vector2(0.5f, 0f);
            knobRt.pivot = new Vector2(0.5f, 0.5f);
            knobRt.anchoredPosition = new Vector2(0f, LeverKnobRestY);
            knobRt.sizeDelta = new Vector2(44f, 44f);
            _leverKnob = knobRt;

            var knobImg = knobGo.AddComponent<Image>();
            knobImg.sprite = ProceduralUiSprites.GetCircle();
            knobImg.color = new Color(0.92f, 0.16f, 0.16f, 1f);
            var knobOutline = knobGo.AddComponent<Outline>();
            knobOutline.effectColor = new Color(0.45f, 0.05f, 0.05f, 0.95f);
            knobOutline.effectDistance = new Vector2(2f, -2f);
            var knobBtn = knobGo.AddComponent<Button>();
            knobBtn.targetGraphic = knobImg;
            knobBtn.onClick.AddListener(() => Spin());
            _leverButton = knobBtn;

            var shineGo = new GameObject("KnobShine", typeof(RectTransform));
            shineGo.layer = parent.gameObject.layer;
            shineGo.transform.SetParent(knobGo.transform, false);
            SetCentered(shineGo.GetComponent<RectTransform>(), new Vector2(-9f, 9f), new Vector2(14f, 10f));
            var shineImg = shineGo.AddComponent<Image>();
            shineImg.sprite = ProceduralUiSprites.GetCircle();
            shineImg.color = new Color(1f, 0.85f, 0.80f, 0.65f);
            shineImg.raycastTarget = false;
        }

        private void RefreshStaticLabels()
        {
            if (_titleText != null) _titleText.text = Loc("slots_title", "TRAGAPERRAS - GARITO 777");
            if (_jackpotPillText != null) _jackpotPillText.text = Loc("slots_jackpot_pill", "JACKPOT 777  x40");
            if (_paytableText != null) _paytableText.text = Loc("slots_paytable", "2x = 1-1.5x   |   3x = 4-8x   |   BILLETE x15   |   777 x40");
            if (_spinLabelText != null) _spinLabelText.text = Loc("slots_spin_button", "GIRAR");
            if (_closeLabelText != null) _closeLabelText.text = Loc("slots_exit", "SALIR");
            for (int r = 0; r < ReelCountValue; r++)
            {
                var reel = _reels[r];
                var symbols = _reelSymbols[r];
                if (reel == null || reel.Cells == null || symbols == null) continue;
                for (int c = 0; c < reel.Cells.Length && c < symbols.Length; c++)
                {
                    if (reel.Cells[c].Label != null) reel.Cells[c].Label.text = SymbolLabel(symbols[c]);
                }
            }
        }

        private GameObject CreateModalBackdrop()
        {
            var go = new GameObject("SlotsModalBackdrop", typeof(RectTransform));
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

        private sealed class ReelCell
        {
            public Image Icon;
            public Text Label;
        }

        private sealed class ReelView
        {
            public RectTransform Strip;
            public ReelCell[] Cells;
            public Outline FrameOutline;
            public Image WinGlow;
        }

        private struct BetChipView
        {
            public int Amount;
            public Button Button;
            public Image Highlight;
        }
    }
}
