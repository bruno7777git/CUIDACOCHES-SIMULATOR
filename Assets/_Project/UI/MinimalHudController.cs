using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;

namespace Cuidacoches.UI
{
    public class MinimalHudController : MonoBehaviour
    {
        private const int MaxQueuedToasts = 8;
        private const float OnboardingToastDurationSeconds = 7f;

        private struct ToastEntry
        {
            public string Text;
            public float Duration;
            public bool Critical;
        }

        [SerializeField] private Text moneyText;
        [SerializeField] private Text promptText;
        [SerializeField] private Text dayBlockText;
        [SerializeField] private Text gradeToastText;
        [SerializeField] private Text vitalsSummaryText;
        [SerializeField] private Text levelXpText;
        [SerializeField] private Text phoneBadgeText;
        [SerializeField] private Text wantedStarsText;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private float toastDurationSeconds = 2.4f;

        [Header("HUD Croto Visuals")]
        [SerializeField] private Image hpBarFill;
        [SerializeField] private Image stBarFill;
        [SerializeField] private Image hungerRingFill;
        [SerializeField] private Image thirstRingFill;
        [SerializeField] private Image peeRingFill;
        [SerializeField] private Image poopRingFill;
        [SerializeField] private Image viceRingFill;
        [SerializeField] private Image xpBarFill;
        [SerializeField] private GameObject promptRoot;
        [SerializeField] private GameObject toastRoot;

        private LocaleService _locale;
        private int _currentDay = 1;
        private TimeBlock _currentBlock = TimeBlock.Morning;
        private WeatherType _currentWeather = WeatherType.Clear;
        private int _level = 1;
        private int _xp = 0;
        private int _unreadMessages = 0;
        private int _wantedStars = 0;
        private bool _isMasked = false;

        private bool _promptVisible;
        private string _promptTable;
        private string _promptKey;
        private string _promptHint;

        private float _toastTimer;
        private readonly List<ToastEntry> _toastQueue = new List<ToastEntry>();
        private bool _onboardingHintShown;
        private float _moneyPunchTimer;
        private CanvasGroup _toastCanvasGroup;
        private CanvasGroup _promptCanvasGroup;
        private bool _subscribed;
        private bool _localeSubscribed;

        private VitalsHudStyler _vitalsStyler;
        private float _targetHp01 = 1f;
        private float _targetSt01 = 1f;
        private float _lastHpValue = 100f;
        private float _lastMaxHp = 100f;
        private float _lastStValue = 100f;
        private bool _hpCritical;
        private bool _stCritical;

        private static readonly Color HpNormalColor = new Color(0.18f, 0.84f, 0.44f, 1f);
        private static readonly Color StNormalColor = new Color(0.95f, 0.72f, 0.16f, 1f);
        private static readonly Color CriticalPulseDark = new Color(0.68f, 0.12f, 0.11f, 1f);
        private static readonly Color CriticalPulseBright = new Color(1.00f, 0.24f, 0.19f, 1f);

        public Text HpValueText => _vitalsStyler != null ? _vitalsStyler.HpValueText : null;
        public Text StValueText => _vitalsStyler != null ? _vitalsStyler.StValueText : null;
        public float TargetHpNormalized => _targetHp01;
        public float TargetStNormalized => _targetSt01;

        private void OnEnable()
        {
            SubscribeEvents();
            SubscribeLocale();
        }

        private void Start()
        {
            if (_locale == null && CoreServices.LocaleService != null)
            {
                AttachLocaleService(CoreServices.LocaleService);
            }
            RefreshDayText();
            RefreshLevelXp();
            RefreshPhoneBadge();
            if (moneyText != null && string.IsNullOrEmpty(moneyText.text)) moneyText.text = "$0";
            if (promptRoot != null && !_promptVisible) promptRoot.SetActive(false);
            if (promptText != null && !_promptVisible) promptText.gameObject.SetActive(false);
            if (toastRoot != null) toastRoot.SetActive(false);
            if (gradeToastText != null) gradeToastText.gameObject.SetActive(false);
            if (wantedStarsText != null) wantedStarsText.gameObject.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            ApplyVitalsStyling();
            RefreshWantedDisplay();
        }

        private void ApplyVitalsStyling()
        {
            if (hpBarFill == null && stBarFill == null) return;
            _vitalsStyler = VitalsHudStyler.ApplyToBars(this, hpBarFill, stBarFill);
            _vitalsStyler?.UpdateReadout(_lastHpValue, _lastMaxHp, _hpCritical, _lastStValue, 100f, _stCritical);
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            UnsubscribeLocale();
        }

        private void Update()
        {
            // El HUD se anima también con el juego pausado (Time.timeScale = 0): si los toasts
            // usaran Time.deltaTime quedarían congelados en pantalla con la pausa o el menú abiertos.
            float dt = Time.unscaledDeltaTime;
            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastCanvasGroup != null)
                {
                    _toastCanvasGroup.alpha = _toastTimer < 0.45f ? Mathf.Clamp01(_toastTimer / 0.45f) : 1f;
                }
                if (_toastTimer <= 0f)
                {
                    if (_toastQueue.Count > 0)
                    {
                        var next = _toastQueue[0];
                        _toastQueue.RemoveAt(0);
                        StartToast(next.Text, next.Duration);
                    }
                    else
                    {
                        if (toastRoot != null) toastRoot.SetActive(false);
                        if (gradeToastText != null) gradeToastText.gameObject.SetActive(false);
                        if (_toastCanvasGroup != null) _toastCanvasGroup.alpha = 1f;
                    }
                }
            }

            if (_moneyPunchTimer > 0f && moneyText != null)
            {
                _moneyPunchTimer -= dt;
                float p = Mathf.Clamp01(_moneyPunchTimer / 0.22f);
                float scale = 1f + 0.14f * p;
                moneyText.transform.localScale = new Vector3(scale, scale, 1f);
                if (_moneyPunchTimer <= 0f) moneyText.transform.localScale = Vector3.one;
            }

            if (_promptCanvasGroup != null && _promptVisible && _promptCanvasGroup.alpha < 1f)
            {
                _promptCanvasGroup.alpha = Mathf.MoveTowards(_promptCanvasGroup.alpha, 1f, dt * 8f);
            }

            UpdateVitalBarVisuals(dt);
        }

        private void UpdateVitalBarVisuals(float dt)
        {
            if (dt <= 0f) return;
            float lerpT = Mathf.Clamp01(dt * 8f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
            Color pulseRed = Color.Lerp(CriticalPulseDark, CriticalPulseBright, pulse);

            if (hpBarFill != null)
            {
                hpBarFill.fillAmount = Mathf.Lerp(hpBarFill.fillAmount, _targetHp01, lerpT);
                hpBarFill.color = _hpCritical ? pulseRed : HpNormalColor;
            }
            if (stBarFill != null)
            {
                stBarFill.fillAmount = Mathf.Lerp(stBarFill.fillAmount, _targetSt01, lerpT);
                stBarFill.color = _stCritical ? pulseRed : StNormalColor;
            }
        }

        public void BindWantedText(Text wantedText)
        {
            wantedStarsText = wantedText;
            RefreshWantedDisplay();
        }

        public void BindUi(LocaleService locale, Text money, Text prompt, Text dayBlock, Text toast, GameObject pause = null)
        {
            moneyText = money;
            promptText = prompt;
            dayBlockText = dayBlock;
            gradeToastText = toast;
            if (pause != null) pausePanel = pause;
            SubscribeEvents();
            AttachLocaleService(locale);

            if (moneyText != null) moneyText.text = "$0";
            if (promptText != null) promptText.gameObject.SetActive(false);
            if (gradeToastText != null) gradeToastText.gameObject.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            RefreshDayText();
        }

        public void ToggleLanguage()
        {
            if (_locale == null) return;
            string next = _locale.CurrentLocaleCode == "es" ? "en" : "es";
            _locale.SetLocale(next);
        }

        private void AttachLocaleService(LocaleService locale)
        {
            UnsubscribeLocale();
            _locale = locale;
            SubscribeLocale();
        }

        private void SubscribeLocale()
        {
            if (_locale == null || _localeSubscribed) return;
            _localeSubscribed = true;
            _locale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void UnsubscribeLocale()
        {
            if (_locale == null || !_localeSubscribed) return;
            _localeSubscribed = false;
            _locale.OnLocaleChanged -= HandleLocaleChanged;
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<MoneyChangedEvent>(HandleMoneyChanged);
            EventBus.Subscribe<InteractionPromptEvent>(HandlePromptChanged);
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Subscribe<ParkingTipCollectedEvent>(HandleParkingTipCollected);
            EventBus.Subscribe<ValetCompletedEvent>(HandleValetCompleted);
            EventBus.Subscribe<WindshieldCleanedEvent>(HandleWindshieldCleaned);
            EventBus.Subscribe<CarScratchedEvent>(HandleCarScratched);
            EventBus.Subscribe<PauseToggledEvent>(HandlePauseToggled);
            EventBus.Subscribe<SurvivalUpdatedEvent>(HandleSurvivalUpdated);
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Subscribe<ExcretionPerformedEvent>(HandleExcretion);
            EventBus.Subscribe<StatusEffectsChangedEvent>(HandleStatusEffectsChanged);
            EventBus.Subscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Subscribe<PlayerKnockedOutEvent>(HandlePlayerKnockedOut);
            EventBus.Subscribe<StreetZoneOwnerChangedEvent>(HandleZoneOwnerChanged);
            EventBus.Subscribe<TentThreatenedEvent>(HandleTentThreatened);
            EventBus.Subscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Subscribe<WeatherChangedEvent>(HandleWeatherChanged);
            EventBus.Subscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Subscribe<CityEventEndedEvent>(HandleCityEventEnded);
            EventBus.Subscribe<StoreRobberyResolvedEvent>(HandleStoreRobberyResolved);
            EventBus.Subscribe<PoorVehicleStateEvent>(HandlePoorVehicleState);
            EventBus.Subscribe<XpGainedEvent>(HandleXpGained);
            EventBus.Subscribe<LevelUpEvent>(HandleLevelUp);
            EventBus.Subscribe<MilestoneCompletedEvent>(HandleMilestoneCompleted);
            EventBus.Subscribe<SkillUnlockedEvent>(HandleSkillUnlocked);
            EventBus.Subscribe<PhoneMessageReceivedEvent>(HandlePhoneMessageReceived);
            EventBus.Subscribe<PhoneMessagesRestoredEvent>(HandlePhoneMessagesRestored);
            EventBus.Subscribe<PhoneToggledEvent>(HandlePhoneToggled);
            EventBus.Subscribe<ItemSoldEvent>(HandleItemSold);
            EventBus.Subscribe<CarTheftAttemptStartedEvent>(HandleCarTheftStarted);
            EventBus.Subscribe<CarTheftAttemptResolvedEvent>(HandleCarTheftResolved);
            EventBus.Subscribe<TerritoryInvasionStartedEvent>(HandleInvasionStarted);
            EventBus.Subscribe<TerritoryInvasionResolvedEvent>(HandleInvasionResolved);
            EventBus.Subscribe<ZonePurchasedEvent>(HandleZonePurchased);
            EventBus.Subscribe<WorkerHiredEvent>(HandleWorkerHired);
            EventBus.Subscribe<WorkerFiredEvent>(HandleWorkerFired);
            EventBus.Subscribe<WorkerCollectedEvent>(HandleWorkerCollected);
            EventBus.Subscribe<WorkerSlackDetectedEvent>(HandleWorkerSlackDetected);
            EventBus.Subscribe<PlayerMarkedStateChangedEvent>(HandleMarkedStateChanged);
            EventBus.Subscribe<EquipmentChangedEvent>(HandleEquipmentChanged);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<MoneyChangedEvent>(HandleMoneyChanged);
            EventBus.Unsubscribe<InteractionPromptEvent>(HandlePromptChanged);
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Unsubscribe<ParkingTipCollectedEvent>(HandleParkingTipCollected);
            EventBus.Unsubscribe<ValetCompletedEvent>(HandleValetCompleted);
            EventBus.Unsubscribe<WindshieldCleanedEvent>(HandleWindshieldCleaned);
            EventBus.Unsubscribe<CarScratchedEvent>(HandleCarScratched);
            EventBus.Unsubscribe<PauseToggledEvent>(HandlePauseToggled);
            EventBus.Unsubscribe<SurvivalUpdatedEvent>(HandleSurvivalUpdated);
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<ExcretionPerformedEvent>(HandleExcretion);
            EventBus.Unsubscribe<StatusEffectsChangedEvent>(HandleStatusEffectsChanged);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Unsubscribe<PlayerKnockedOutEvent>(HandlePlayerKnockedOut);
            EventBus.Unsubscribe<StreetZoneOwnerChangedEvent>(HandleZoneOwnerChanged);
            EventBus.Unsubscribe<TentThreatenedEvent>(HandleTentThreatened);
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Unsubscribe<WeatherChangedEvent>(HandleWeatherChanged);
            EventBus.Unsubscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Unsubscribe<CityEventEndedEvent>(HandleCityEventEnded);
            EventBus.Unsubscribe<StoreRobberyResolvedEvent>(HandleStoreRobberyResolved);
            EventBus.Unsubscribe<PoorVehicleStateEvent>(HandlePoorVehicleState);
            EventBus.Unsubscribe<XpGainedEvent>(HandleXpGained);
            EventBus.Unsubscribe<LevelUpEvent>(HandleLevelUp);
            EventBus.Unsubscribe<MilestoneCompletedEvent>(HandleMilestoneCompleted);
            EventBus.Unsubscribe<SkillUnlockedEvent>(HandleSkillUnlocked);
            EventBus.Unsubscribe<PhoneMessageReceivedEvent>(HandlePhoneMessageReceived);
            EventBus.Unsubscribe<PhoneMessagesRestoredEvent>(HandlePhoneMessagesRestored);
            EventBus.Unsubscribe<PhoneToggledEvent>(HandlePhoneToggled);
            EventBus.Unsubscribe<ItemSoldEvent>(HandleItemSold);
            EventBus.Unsubscribe<CarTheftAttemptStartedEvent>(HandleCarTheftStarted);
            EventBus.Unsubscribe<CarTheftAttemptResolvedEvent>(HandleCarTheftResolved);
            EventBus.Unsubscribe<TerritoryInvasionStartedEvent>(HandleInvasionStarted);
            EventBus.Unsubscribe<TerritoryInvasionResolvedEvent>(HandleInvasionResolved);
            EventBus.Unsubscribe<ZonePurchasedEvent>(HandleZonePurchased);
            EventBus.Unsubscribe<WorkerHiredEvent>(HandleWorkerHired);
            EventBus.Unsubscribe<WorkerFiredEvent>(HandleWorkerFired);
            EventBus.Unsubscribe<WorkerCollectedEvent>(HandleWorkerCollected);
            EventBus.Unsubscribe<WorkerSlackDetectedEvent>(HandleWorkerSlackDetected);
            EventBus.Unsubscribe<PlayerMarkedStateChangedEvent>(HandleMarkedStateChanged);
            EventBus.Unsubscribe<EquipmentChangedEvent>(HandleEquipmentChanged);
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            ShowToast("toast_arrested", 0, true);
        }

        private void HandlePlayerKnockedOut(PlayerKnockedOutEvent evt)
        {
            ShowToast("toast_ko_robbed", 0, true);
        }

        private void HandleZoneOwnerChanged(StreetZoneOwnerChangedEvent evt)
        {
            if (evt.NewOwnerId == "Player")
            {
                ShowToast("toast_zone_conquered", 0);
            }
        }

        private void HandleTentThreatened(TentThreatenedEvent evt)
        {
            ShowToast("toast_tent_raid", 0, true);
        }

        private void HandleStatusEffectsChanged(StatusEffectsChangedEvent evt)
        {
            if (evt.HasSmell) ShowToast("toast_accident", 0);
            else if (evt.HasHangover) ShowToast("toast_hangover", 0);
            else if (evt.HasWithdrawal) ShowToast("toast_withdrawal", 0);
        }

        private void HandleSurvivalUpdated(SurvivalUpdatedEvent evt)
        {
            float maxHp = 100f + Cuidacoches.Gameplay.Progression.StartingTraitApplier.AppliedMaxHealthBonus;
            if (Cuidacoches.Gameplay.Progression.ProgressionRuntime.Instance != null &&
                Cuidacoches.Gameplay.Progression.ProgressionRuntime.Instance.SkillTree != null)
            {
                maxHp += Cuidacoches.Gameplay.Progression.ProgressionRuntime.Instance.SkillTree.Modifiers.MaxHealthBonus;
            }
            float hp01 = Mathf.Clamp01(evt.Health / Mathf.Max(1f, maxHp));
            float st01 = Mathf.Clamp01(evt.Stamina / 100f);
            _lastHpValue = evt.Health;
            _lastMaxHp = Mathf.Max(1f, maxHp);
            _lastStValue = evt.Stamina;
            _targetHp01 = hp01;
            _targetSt01 = st01;
            _hpCritical = evt.Health < maxHp * 0.30f;
            _stCritical = evt.Stamina < 25f;

            if (_vitalsStyler == null && (hpBarFill != null || stBarFill != null)) ApplyVitalsStyling();
            _vitalsStyler?.UpdateReadout(_lastHpValue, _lastMaxHp, _hpCritical, _lastStValue, 100f, _stCritical);

            if (!Application.isPlaying)
            {
                UpdateBar(hpBarFill, hp01, _hpCritical, HpNormalColor);
                UpdateBar(stBarFill, st01, _stCritical, StNormalColor);
            }
            UpdateRing(hungerRingFill, evt.Hunger / 100f, evt.Hunger < 25f, new Color(0.96f, 0.62f, 0.04f));
            UpdateRing(thirstRingFill, evt.Thirst / 100f, evt.Thirst < 25f, new Color(0.22f, 0.74f, 0.97f));
            UpdateRing(peeRingFill, evt.Bladder / 100f, evt.Bladder > 75f, new Color(0.98f, 0.80f, 0.08f));
            UpdateRing(poopRingFill, evt.Bowel / 100f, evt.Bowel > 75f, new Color(0.69f, 0.48f, 0.26f));
            UpdateRing(viceRingFill, evt.MaxCraving / 100f, evt.MaxCraving >= 70f, new Color(0.75f, 0.52f, 0.99f));

            if (vitalsSummaryText == null) return;
            // Adaptive ultra-clean readout: only highlights low/urgent values prominently
            vitalsSummaryText.text =
                $"HP {(int)evt.Health}  EN {(int)evt.Energy}  H {(int)evt.Hunger}  T {(int)evt.Thirst}  P {(int)evt.Bladder}  K {(int)evt.Bowel}  V {(int)evt.MaxCraving}";
            vitalsSummaryText.color = (evt.Hunger < 20f || evt.Thirst < 20f || evt.Bladder > 80f || evt.Bowel > 80f || evt.MaxCraving >= 70f)
                ? new Color(1f, 0.45f, 0.35f)
                : new Color(0.85f, 0.88f, 0.90f, 0.72f);
        }

        private static void UpdateBar(Image img, float amount01, bool critical, Color normalColor)
        {
            if (img == null) return;
            img.fillAmount = Mathf.Clamp01(amount01);
            img.color = critical ? new Color(1f, 0.20f, 0.17f) : normalColor;
        }

        private static void UpdateRing(Image img, float amount01, bool critical, Color normalColor)
        {
            if (img == null) return;
            img.fillAmount = Mathf.Clamp01(amount01);
            img.color = critical ? new Color(1f, 0.20f, 0.17f) : normalColor;
        }

        public void BindCrotoVisuals(
            Image hpFill,
            Image stFill,
            Image hungerRing,
            Image thirstRing,
            Image peeRing,
            Image poopRing,
            Image viceRing,
            GameObject promptContainer,
            GameObject toastContainer,
            Image xpFill = null)
        {
            hpBarFill = hpFill;
            stBarFill = stFill;
            hungerRingFill = hungerRing;
            thirstRingFill = thirstRing;
            peeRingFill = peeRing;
            poopRingFill = poopRing;
            viceRingFill = viceRing;
            promptRoot = promptContainer;
            toastRoot = toastContainer;
            if (xpFill != null) xpBarFill = xpFill;
            ApplyVitalsStyling();
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            _currentDay = evt.DayNumber;
            _currentBlock = TimeBlock.Morning;
            RefreshDayText();
            ShowToast(evt.UsedCardboard ? "toast_slept_cardboard" : "toast_slept_tent", 0, true);
        }

        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt)
        {
            _currentDay = evt.DayNumber;
            _currentBlock = evt.TimeBlock;
            RefreshDayText();
            string key = evt.TimeBlock switch
            {
                TimeBlock.Morning => "toast_time_morning",
                TimeBlock.Afternoon => "toast_time_afternoon",
                _ => "toast_time_night"
            };
            ShowToast(key, 0);
        }

        private void HandleWeatherChanged(WeatherChangedEvent evt)
        {
            _currentWeather = evt.WeatherType;
            RefreshDayText();
            ShowToast("toast_weather_changed", 0);
        }

        private void HandleCityEventStarted(CityEventStartedEvent evt)
        {
            ShowToast("toast_event_started", 0);
        }

        private void HandleCityEventEnded(CityEventEndedEvent evt)
        {
            ShowToast("toast_event_ended", 0);
        }

        private void HandleStoreRobberyResolved(StoreRobberyResolvedEvent evt)
        {
            if (evt.ShopDiscountGranted) ShowToast("toast_shop_discount", 0);
            else if (evt.Action == StoreRobberyAction.Ignored) ShowToast("toast_robbery_ignored", 0);
            else ShowToast("toast_robbery_resolved", 0);
        }

        private void HandlePoorVehicleState(PoorVehicleStateEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.ToastKey)) ShowToast(evt.ToastKey, 0);
        }

        private void HandleXpGained(XpGainedEvent evt)
        {
            _level = evt.Level;
            _xp = evt.CurrentXp;
            RefreshLevelXp();
            if (evt.Amount > 0)
            {
                ShowToastText($"+{evt.Amount} XP");
            }
        }

        private void HandleLevelUp(LevelUpEvent evt)
        {
            _level = evt.NewLevel;
            RefreshLevelXp();
            bool isEn = IsEnglishLocale();
            string pattern = _locale != null ? _locale.GetString("UI_Strings", "toast_level_up") : "[UI_Strings:toast_level_up]";
            string text = pattern.StartsWith("[")
                ? (isEn ? $"Level {evt.NewLevel}" : $"Nivel {evt.NewLevel}")
                : string.Format(pattern, evt.NewLevel);
            if (Application.isPlaying)
            {
                text += isEn
                    ? " · Skill point available in the phone [Tab]"
                    : " · Punto de habilidad disponible en el celular [Tab]";
            }
            ShowToastText(text);
        }

        private void HandleMilestoneCompleted(MilestoneCompletedEvent evt)
        {
            string generic = _locale != null ? _locale.GetString("UI_Strings", "toast_milestone_completed") : null;
            if (string.IsNullOrEmpty(generic) || generic.StartsWith("["))
            {
                generic = IsEnglishLocale() ? "Milestone completed!" : "¡Meta cumplida!";
            }

            string title = ResolveLocaleEntry(evt.TitleKey);
            string text = title ?? generic;
            if (evt.UnlockedTrait != StartingTraitId.None)
            {
                string traitName = ResolveTraitName(evt.UnlockedTrait);
                if (!string.IsNullOrEmpty(traitName))
                {
                    text += IsEnglishLocale()
                        ? $" · Trait unlocked: {traitName}"
                        : $" · Rasgo desbloqueado: {traitName}";
                }
            }
            ShowToastText(text);
        }

        private string ResolveLocaleEntry(string key)
        {
            if (string.IsNullOrEmpty(key) || _locale == null) return null;
            string value = _locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? null : value;
        }

        private string ResolveTraitName(StartingTraitId trait)
        {
            string key = trait switch
            {
                StartingTraitId.FunctionalAlcoholic => "trait_functional_alcoholic_name",
                StartingTraitId.ExBoxer => "trait_ex_boxer_name",
                StartingTraitId.NoTentHardMode => "trait_no_tent_hard_mode_name",
                _ => null
            };
            string resolved = ResolveLocaleEntry(key);
            if (resolved != null) return resolved;
            // En EditMode los tests publican hitos con un lookup mínimo sin claves de rasgo;
            // en runtime siempre mencionamos el rasgo aunque falte la tabla.
            if (!Application.isPlaying) return null;
            bool isEn = IsEnglishLocale();
            return trait switch
            {
                StartingTraitId.FunctionalAlcoholic => isEn ? "Functional Alcoholic" : "Alcohólico Funcional",
                StartingTraitId.ExBoxer => isEn ? "Ex-Boxer" : "Ex-Boxeador",
                StartingTraitId.NoTentHardMode => isEn ? "No Tent (Hardcore)" : "Sin Carpa (Hardcore)",
                _ => null
            };
        }

        private void HandleSkillUnlocked(SkillUnlockedEvent evt)
        {
            ShowToast("toast_skill_unlocked", 0);
        }

        private void HandlePhoneMessageReceived(PhoneMessageReceivedEvent evt)
        {
            _unreadMessages++;
            RefreshPhoneBadge();
            ShowToast("toast_phone_message", 0);
        }

        private void HandlePhoneMessagesRestored(PhoneMessagesRestoredEvent evt)
        {
            _unreadMessages = Mathf.Max(0, evt.UnreadCount);
            RefreshPhoneBadge();
        }

        private void HandleItemSold(ItemSoldEvent evt)
        {
            ShowToast("toast_item_sold", evt.TotalRevenue);
        }

        private void HandleCarTheftStarted(CarTheftAttemptStartedEvent evt)
        {
            ShowToast("toast_car_theft_started", 0);
        }

        private void HandleCarTheftResolved(CarTheftAttemptResolvedEvent evt)
        {
            if (evt.PreventedByPlayer) ShowToast("toast_car_theft_saved", 0);
            else if (!evt.PreventedByWorker) ShowToast("toast_car_theft_failed", 0);
        }

        private void HandleInvasionStarted(TerritoryInvasionStartedEvent evt)
        {
            ShowToast("toast_invasion_started", 0, true);
        }

        private void HandleInvasionResolved(TerritoryInvasionResolvedEvent evt)
        {
            ShowToast("toast_invasion_resolved", 0, true);
        }

        private void HandleZonePurchased(ZonePurchasedEvent evt)
        {
            ShowToast("toast_zone_purchased", 0);
        }

        private void HandleWorkerHired(WorkerHiredEvent evt)
        {
            ShowToast("toast_worker_hired", 0);
        }

        private void HandleWorkerFired(WorkerFiredEvent evt)
        {
            ShowToast("toast_worker_fired", 0);
        }

        private void HandleWorkerCollected(WorkerCollectedEvent evt)
        {
            if (evt.DeclaredPaid > 0) ShowToast("toast_worker_collected", evt.DeclaredPaid);
            else if (evt.SkimmedRecovered > 0) ShowToast("toast_worker_skim_recovered", evt.SkimmedRecovered);
        }

        private void HandleWorkerSlackDetected(WorkerSlackDetectedEvent evt)
        {
            ShowToast("toast_worker_slacking", 0);
        }

        private void HandleMarkedStateChanged(PlayerMarkedStateChangedEvent evt)
        {
            _wantedStars = Mathf.Clamp(evt.WantedStars, 0, 3);
            _isMasked = evt.IsMasked;
            RefreshWantedDisplay();
        }

        private void HandleEquipmentChanged(EquipmentChangedEvent evt)
        {
            if (evt.Slot != GearSlot.FaceMask) return;
            _isMasked = evt.Equipped;
            RefreshWantedDisplay();
        }

        private void RefreshWantedDisplay()
        {
            if (wantedStarsText == null) return;
            bool visible = _wantedStars > 0 || _isMasked;
            wantedStarsText.gameObject.SetActive(visible);
            if (!visible)
            {
                wantedStarsText.text = string.Empty;
                return;
            }
            string wanted = _locale != null ? _locale.GetString("UI_Strings", "hud_wanted") : "WANTED";
            string mask = _locale != null ? _locale.GetString("UI_Strings", "hud_mask_on") : "MASK";
            string stars = _wantedStars > 0 ? " " + new string('*', _wantedStars) : string.Empty;
            string text = _wantedStars > 0 ? wanted + stars : string.Empty;
            if (_isMasked) text += (text.Length > 0 ? " - " : string.Empty) + mask;
            wantedStarsText.text = text;
        }

        private void HandlePhoneToggled(PhoneToggledEvent evt)
        {
            if (evt.IsOpen && evt.ActiveTab == PhoneAppTab.Messages)
            {
                _unreadMessages = 0;
                RefreshPhoneBadge();
            }
        }

        public void SetLevelXpText(Text text)
        {
            levelXpText = text;
            RefreshLevelXp();
        }

        public void SetPhoneBadgeText(Text text)
        {
            phoneBadgeText = text;
            RefreshPhoneBadge();
        }

        private void RefreshLevelXp()
        {
            if (xpBarFill != null)
            {
                float needed = Mathf.Max(1f, Mathf.Round(100f * Mathf.Pow(Mathf.Max(1, _level), 1.45f)));
                xpBarFill.fillAmount = Mathf.Clamp01(_xp / needed);
            }
            if (levelXpText == null) return;
            string pattern = _locale != null ? _locale.GetString("UI_Strings", "hud_level_xp") : "[UI_Strings:hud_level_xp]";
            levelXpText.text = pattern.StartsWith("[") ? $"Lv {_level} · {_xp} XP" : string.Format(pattern, _level, _xp);
        }

        private void RefreshPhoneBadge()
        {
            if (phoneBadgeText == null) return;
            if (_unreadMessages <= 0)
            {
                phoneBadgeText.text = string.Empty;
                return;
            }
            string pattern = _locale != null ? _locale.GetString("UI_Strings", "phone_unread_badge") : "[UI_Strings:phone_unread_badge]";
            phoneBadgeText.text = pattern.StartsWith("[") ? _unreadMessages.ToString() : string.Format(pattern, _unreadMessages);
        }

        private void HandleExcretion(ExcretionPerformedEvent evt)
        {
            ShowToast(evt.IsPoop ? "toast_poop_done" : "toast_pee_done", 0);
        }

        public void SetVitalsText(Text text) => vitalsSummaryText = text;

        private void HandleValetCompleted(ValetCompletedEvent evt)
        {
            ShowToast("valet_complete_toast", evt.TipAmount);
        }

        private void HandleWindshieldCleaned(WindshieldCleanedEvent evt)
        {
            ShowToast("windshield_done_toast", evt.TipAmount);
        }

        private void HandleCarScratched(CarScratchedEvent evt)
        {
            ShowToast("car_scratched_toast", 0);
        }

        private void ShowToast(string key, int tipAmount, bool critical = false)
        {
            if (gradeToastText == null) return;
            // Antes de Start el HUD todavía no se suscribió al LocaleService y un evento temprano
            // (p. ej. el SMS inicial) dejaba la clave cruda "toast_phone_message" en pantalla.
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            string label = locale != null ? locale.GetString("UI_Strings", key) : key;
            ShowToastText(tipAmount > 0 ? $"{label} +${tipAmount}" : label, -1f, critical);
        }

        private void ShowToastText(string text, float duration = -1f, bool critical = false)
        {
            if (gradeToastText == null) return;
            if (string.IsNullOrEmpty(text)) return;
            EnqueueToast(text, duration > 0f ? duration : toastDurationSeconds, critical);
        }

        /// <summary>
        /// Encola un aviso en el HUD. En juego la cola es FIFO y muestra un toast por vez;
        /// en EditMode (sin Update que la drene) se muestra el último de inmediato.
        /// </summary>
        private void EnqueueToast(string text, float duration, bool critical)
        {
            // Colapsar repeticiones consecutivas idénticas (p. ej. toast_accident al consumir).
            if (_toastTimer > 0f && _toastQueue.Count == 0 && gradeToastText != null && gradeToastText.text == text)
            {
                return;
            }
            if (_toastQueue.Count > 0 && _toastQueue[_toastQueue.Count - 1].Text == text)
            {
                return;
            }

            if (!Application.isPlaying)
            {
                StartToast(text, duration);
                return;
            }

            if (_toastTimer <= 0f && _toastQueue.Count == 0)
            {
                StartToast(text, duration);
                return;
            }

            if (_toastQueue.Count >= MaxQueuedToasts)
            {
                if (!critical) return;
                int removeIndex = _toastQueue.FindLastIndex(e => !e.Critical);
                if (removeIndex < 0) return;
                _toastQueue.RemoveAt(removeIndex);
            }
            _toastQueue.Add(new ToastEntry { Text = text, Duration = duration, Critical = critical });
        }

        private void StartToast(string text, float duration)
        {
            if (gradeToastText == null) return;
            gradeToastText.text = text;
            if (toastRoot != null)
            {
                if (_toastCanvasGroup == null && !toastRoot.TryGetComponent(out _toastCanvasGroup))
                {
                    _toastCanvasGroup = toastRoot.AddComponent<CanvasGroup>();
                }
                _toastCanvasGroup.alpha = 1f;
                toastRoot.SetActive(true);
            }
            else if (_toastCanvasGroup != null)
            {
                _toastCanvasGroup.alpha = 1f;
            }
            gradeToastText.gameObject.SetActive(true);
            _toastTimer = duration;
        }

        /// <summary>
        /// Cartel de onboarding mínimo al confirmar una partida nueva: ciclo de trabajo y teclas básicas.
        /// Se muestra una sola vez por partida y dura más que un toast común.
        /// </summary>
        public void ShowOnboardingHint()
        {
            if (_onboardingHintShown) return;
            _onboardingHintShown = true;
            string text = IsEnglishLocale()
                ? "Call cars with [E] → guide or park them → get paid. [Tab] Phone · [I] Inventory · [Esc] Pause"
                : "Llamá autos con [E] → guialos o estacionalos → cobrá. [Tab] Celular · [I] Inventario · [Esc] Pausa";
            EnqueueToast(text, OnboardingToastDurationSeconds, true);
        }

        private bool IsEnglishLocale()
        {
            if (_locale != null) return _locale.CurrentLocaleCode == "en";
            return CoreServices.LocaleService != null && CoreServices.LocaleService.CurrentLocaleCode == "en";
        }

        private void HandlePauseToggled(PauseToggledEvent evt)
        {
            if (pausePanel != null)
            {
                pausePanel.SetActive(evt.IsPaused);
            }
        }

        private void HandleMoneyChanged(MoneyChangedEvent evt)
        {
            if (moneyText != null)
            {
                moneyText.text = $"${evt.NewBalance}";
                if (evt.Delta > 0 && Application.isPlaying)
                {
                    _moneyPunchTimer = 0.22f;
                }
            }
        }

        private void HandlePromptChanged(InteractionPromptEvent evt)
        {
            _promptVisible = evt.Visible;
            _promptTable = evt.TableName;
            _promptKey = evt.EntryKey;
            _promptHint = evt.KeyHint;
            RefreshPromptText();
        }

        private void HandleParkingCompleted(ParkingCompletedEvent evt)
        {
            if (gradeToastText == null) return;
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            bool isEn = IsEnglishLocale();
            string key = evt.Grade switch
            {
                ParkingGrade.Millimetric => "grade_millimetric",
                ParkingGrade.Good => "grade_good",
                ParkingGrade.Poor => "grade_poor",
                _ => "grade_crashed"
            };
            string label = locale != null ? locale.GetString("UI_Strings", key) : key;
            if (evt.Grade == ParkingGrade.Crashed)
            {
                ShowToastText(label);
                return;
            }
            if (evt.RefusedPayment)
            {
                string refused = ResolveLocaleEntry("toast_parking_refused_pay")
                    ?? (isEn ? "Refused to pay" : "No te quiso pagar");
                ShowToastText($"{label} · {refused} ($0)");
                return;
            }
            if (evt.TipAmount <= 0)
            {
                ShowToastText(label);
                return;
            }

            var mods = new List<string>();
            if (evt.VestBonusApplied)
            {
                mods.Add(ResolveLocaleEntry("toast_tip_mod_vest") ?? (isEn ? "Vest ×1.2" : "Chaleco ×1.2"));
            }
            if (evt.SkillTipMultiplier > 0f && Mathf.Abs(evt.SkillTipMultiplier - 1f) > 0.01f)
            {
                string formatted = evt.SkillTipMultiplier.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                string pattern = ResolveLocaleEntry("toast_tip_mod_skill") ?? (isEn ? "Skill ×{0}" : "Hab. ×{0}");
                mods.Add(string.Format(pattern, formatted));
            }
            if (evt.EventTipMultiplier > 0f && Mathf.Abs(evt.EventTipMultiplier - 1f) > 0.01f)
            {
                string formatted = evt.EventTipMultiplier.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                string pattern = ResolveLocaleEntry("toast_tip_mod_event") ?? (isEn ? "Event ×{0}" : "Evento ×{0}");
                mods.Add(string.Format(pattern, formatted));
            }
            if (evt.IsIllegalZone)
            {
                mods.Add(ResolveLocaleEntry("toast_tip_mod_double_park") ?? (isEn ? "Double-park" : "Doble fila"));
            }

            if (mods.Count > 0)
            {
                ShowToastText($"{label} +${evt.TipAmount} ({string.Join(" · ", mods)})");
            }
            else
            {
                ShowToastText($"{label} +${evt.TipAmount}");
            }
        }

        private void HandleParkingTipCollected(ParkingTipCollectedEvent evt)
        {
            if (gradeToastText == null || evt.TipAmount <= 0) return;
            bool isEn = IsEnglishLocale();
            string label = evt.WasDefended
                ? (isEn ? "Tip + defense bonus" : "Propina + defensa")
                : (isEn ? "Tip collected" : "Propina cobrada");
            ShowToastText($"{label} +${evt.TipAmount}");
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshDayText();
            RefreshPromptText();
            RefreshLevelXp();
            RefreshPhoneBadge();
            RefreshWantedDisplay();
        }

        /// <summary>
        /// Relee el estado vivo (reloj, clima, billetera y progresión) y refresca los textos del HUD.
        /// Cargar una partida guardada restaura esos valores sin publicar los eventos que normalmente
        /// alimentan estos textos, así que sin esto el HUD queda mostrando el día, la plata y el nivel
        /// de una partida nueva.
        /// </summary>
        public void RefreshFromRuntime()
        {
            var time = FindAnyObjectByType<Cuidacoches.Gameplay.World.TimeOfDaySystem>();
            if (time != null && time.Clock != null)
            {
                _currentDay = time.Clock.DayNumber;
                _currentBlock = time.Clock.CurrentBlock;
            }

            var weather = FindAnyObjectByType<Cuidacoches.Gameplay.World.WeatherSystem>();
            if (weather != null) _currentWeather = weather.CurrentWeather;

            var bootstrap = FindAnyObjectByType<Cuidacoches.Gameplay.Core.GameBootstrap>();
            if (bootstrap != null && bootstrap.Wallet != null && moneyText != null)
            {
                moneyText.text = $"${bootstrap.Wallet.Balance}";
            }
            if (bootstrap != null && bootstrap.PhoneState != null)
            {
                _unreadMessages = bootstrap.PhoneState.UnreadCount;
                RefreshPhoneBadge();
            }

            var progression = FindAnyObjectByType<Cuidacoches.Gameplay.Progression.ProgressionRuntime>();
            if (progression != null && progression.State != null)
            {
                _level = progression.State.Level;
                _xp = progression.State.Xp;
            }

            RefreshDayText();
            RefreshLevelXp();
        }

        private void RefreshDayText()
        {
            if (dayBlockText == null) return;
            string key = _currentBlock switch
            {
                TimeBlock.Morning => "hud_day_morning",
                TimeBlock.Afternoon => "hud_day_afternoon",
                _ => "hud_day_night"
            };
            string pattern = _locale != null ? _locale.GetString("UI_Strings", key) : $"Day {_currentDay}";
            string text = string.Format(pattern, _currentDay);
            if (_locale != null)
            {
                string weather = _locale.GetString("UI_Strings", WeatherKey(_currentWeather));
                if (!string.IsNullOrEmpty(weather) && !weather.StartsWith("["))
                {
                    text += " · " + weather;
                }
            }
            dayBlockText.text = text;
        }

        private static string WeatherKey(WeatherType type)
        {
            switch (type)
            {
                case WeatherType.Heatwave: return "weather_heatwave";
                case WeatherType.Cold: return "weather_cold";
                case WeatherType.Rain: return "weather_rain";
                case WeatherType.Snow: return "weather_snow";
                default: return "weather_clear";
            }
        }

        private void RefreshPromptText()
        {
            if (promptText == null) return;
            if (!_promptVisible)
            {
                if (promptRoot != null) promptRoot.SetActive(false);
                promptText.gameObject.SetActive(false);
                return;
            }

            string localized = _locale != null ? _locale.GetString(_promptTable, _promptKey) : _promptKey;
            promptText.text = string.IsNullOrEmpty(_promptHint) ? localized : $"[{_promptHint}] {localized}";
            if (promptRoot != null)
            {
                bool wasInactive = !promptRoot.activeSelf;
                promptRoot.SetActive(true);
                if (Application.isPlaying)
                {
                    if (_promptCanvasGroup == null && !promptRoot.TryGetComponent(out _promptCanvasGroup))
                    {
                        _promptCanvasGroup = promptRoot.AddComponent<CanvasGroup>();
                    }
                    if (wasInactive) _promptCanvasGroup.alpha = 0f;
                }
            }
            promptText.gameObject.SetActive(true);
        }
    }
}
