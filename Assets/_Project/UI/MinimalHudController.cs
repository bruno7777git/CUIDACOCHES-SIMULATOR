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
        [SerializeField] private Text moneyText;
        [SerializeField] private Text promptText;
        [SerializeField] private Text dayBlockText;
        [SerializeField] private Text gradeToastText;
        [SerializeField] private Text vitalsSummaryText;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private float toastDurationSeconds = 2.4f;

        private LocaleService _locale;
        private int _currentDay = 1;
        private TimeBlock _currentBlock = TimeBlock.Morning;
        private WeatherType _currentWeather = WeatherType.Clear;

        private bool _promptVisible;
        private string _promptTable;
        private string _promptKey;
        private string _promptHint;

        private float _toastTimer;
        private bool _subscribed;
        private bool _localeSubscribed;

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
            if (moneyText != null && string.IsNullOrEmpty(moneyText.text)) moneyText.text = "$0";
            if (promptText != null && !_promptVisible) promptText.gameObject.SetActive(false);
            if (gradeToastText != null) gradeToastText.gameObject.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            UnsubscribeLocale();
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f && gradeToastText != null)
                {
                    gradeToastText.gameObject.SetActive(false);
                }
            }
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
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<MoneyChangedEvent>(HandleMoneyChanged);
            EventBus.Unsubscribe<InteractionPromptEvent>(HandlePromptChanged);
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParkingCompleted);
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
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            ShowToast("toast_arrested", 0);
        }

        private void HandlePlayerKnockedOut(PlayerKnockedOutEvent evt)
        {
            ShowToast("toast_ko_robbed", 0);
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
            ShowToast("toast_tent_raid", 0);
        }

        private void HandleStatusEffectsChanged(StatusEffectsChangedEvent evt)
        {
            if (evt.HasSmell) ShowToast("toast_accident", 0);
            else if (evt.HasHangover) ShowToast("toast_hangover", 0);
            else if (evt.HasWithdrawal) ShowToast("toast_withdrawal", 0);
        }

        private void HandleSurvivalUpdated(SurvivalUpdatedEvent evt)
        {
            if (vitalsSummaryText == null) return;
            // Adaptive ultra-clean readout: only highlights low/urgent values prominently
            vitalsSummaryText.text =
                $"HP {(int)evt.Health}  EN {(int)evt.Energy}  H {(int)evt.Hunger}  T {(int)evt.Thirst}  P {(int)evt.Bladder}  K {(int)evt.Bowel}  V {(int)evt.MaxCraving}";
            vitalsSummaryText.color = (evt.Hunger < 20f || evt.Thirst < 20f || evt.Bladder > 80f || evt.Bowel > 80f || evt.MaxCraving >= 70f)
                ? new Color(1f, 0.45f, 0.35f)
                : new Color(0.85f, 0.88f, 0.90f, 0.72f);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            _currentDay = evt.DayNumber;
            _currentBlock = TimeBlock.Morning;
            RefreshDayText();
            ShowToast(evt.UsedCardboard ? "toast_slept_cardboard" : "toast_slept_tent", 0);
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

        private void ShowToast(string key, int tipAmount)
        {
            if (gradeToastText == null) return;
            string label = _locale != null ? _locale.GetString("UI_Strings", key) : key;
            gradeToastText.text = tipAmount > 0 ? $"{label} +${tipAmount}" : label;
            gradeToastText.gameObject.SetActive(true);
            _toastTimer = toastDurationSeconds;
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
            string key = evt.Grade switch
            {
                ParkingGrade.Millimetric => "grade_millimetric",
                ParkingGrade.Good => "grade_good",
                ParkingGrade.Poor => "grade_poor",
                _ => "grade_crashed"
            };
            string label = _locale != null ? _locale.GetString("UI_Strings", key) : key;
            gradeToastText.text = evt.TipAmount > 0 ? $"{label} +${evt.TipAmount}" : label;
            gradeToastText.gameObject.SetActive(true);
            _toastTimer = toastDurationSeconds;
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshDayText();
            RefreshPromptText();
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
                promptText.gameObject.SetActive(false);
                return;
            }

            string localized = _locale != null ? _locale.GetString(_promptTable, _promptKey) : _promptKey;
            promptText.text = string.IsNullOrEmpty(_promptHint) ? localized : $"[{_promptHint}] {localized}";
            promptText.gameObject.SetActive(true);
        }
    }
}
