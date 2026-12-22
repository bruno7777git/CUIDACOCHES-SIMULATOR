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
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private float toastDurationSeconds = 2.4f;

        private LocaleService _locale;
        private int _currentDay = 1;
        private TimeBlock _currentBlock = TimeBlock.Morning;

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
        }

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
            dayBlockText.text = string.Format(pattern, _currentDay);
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
