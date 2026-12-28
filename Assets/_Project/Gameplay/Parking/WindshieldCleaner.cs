using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Parking
{
    public class WindshieldCleaner : MonoBehaviour
    {
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float scrubSensitivity = 0.0045f;
        [SerializeField] private float insultChance = 0.22f;

        private WalletSystem _wallet;
        private InputActionMap _cleanMap;
        private InputActionMap _onFootMap;
        private InputAction _scrubMoveAction;
        private InputAction _exitCleanAction;

        private WindshieldZone _activeZone;
        private ParkingGuideController _guide;
        private ExternalFirstPersonParkController _externalPark;
        private bool _cleaningSessionActive;
        private float _cursorU = 0.5f;
        private float _cursorV = 0.5f;
        private int _lastReportedPercent = -1;
        private bool _subscribed;

        public bool IsCleaning => _cleaningSessionActive || _activeZone != null;
        public float CleanProgress01 => _activeZone != null ? _activeZone.Grid.CleanRatio : 0f;
        public event Action<float> OnProgressChanged;

        private void Awake()
        {
            BindInput();
            SubscribeTrafficEvents();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PrisonEnteredEvent>(HandlePrisonEntered);
            SubscribeTrafficEvents();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PrisonEnteredEvent>(HandlePrisonEntered);
            UnsubscribeTrafficEvents();
            ForceCancel(honk: false);
        }

        private void HandlePrisonEntered(PrisonEnteredEvent evt)
        {
            ForceCancel(honk: false);
        }

        private void OnDestroy()
        {
            UnsubscribeTrafficEvents();
            bool shouldRestorePlayer = playerController != null
                                       && playerController.gameObject.activeInHierarchy
                                       && gameObject.scene.isLoaded;
            if (!shouldRestorePlayer)
            {
                _activeZone = null;
                _cleaningSessionActive = false;
                _lastReportedPercent = -1;
                if (_cleanMap != null && _cleanMap.enabled) _cleanMap.Disable();
                return;
            }
            ForceCancel(honk: false);
        }

        public void ConfigureRuntime(FirstPersonController fps, WalletSystem wallet, InputActionAsset actions)
        {
            playerController = fps;
            _wallet = wallet;
            if (actions != null) inputActions = actions;
            BindInput();
            SubscribeTrafficEvents();
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        public void BeginCleaning(WindshieldZone zone)
        {
            if (IsCleaning || zone == null || zone.IsCleaned) return;
            if (_guide == null) _guide = FindAnyObjectByType<ParkingGuideController>();
            if (_guide != null && _guide.IsBusy) return;
            if (_externalPark == null) _externalPark = FindAnyObjectByType<ExternalFirstPersonParkController>();
            if (_externalPark != null && _externalPark.IsActive) return;

            _activeZone = zone;
            _cleaningSessionActive = true;
            _cursorU = 0.5f;
            _cursorV = 0.5f;
            _lastReportedPercent = -1;
            _onFootMap?.Disable();
            if (playerController != null) playerController.enabled = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _cleanMap?.Enable();
            PublishCleaningPrompt(force: true);
        }

        public void ForceCancel(bool honk)
        {
            var zone = _activeZone;
            if (!_cleaningSessionActive && zone == null) return;

            _activeZone = null;
            _cleaningSessionActive = false;
            _lastReportedPercent = -1;
            _cleanMap?.Disable();
            _onFootMap?.Enable();
            if (playerController != null)
            {
                playerController.enabled = true;
                playerController.SetMovementLocked(false);
            }

            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            if (honk && zone != null)
            {
                EventBus.Publish(new DriverBarkEvent(zone.transform.position + Vector3.up * 2f, "Barks_Strings", "bark_green_light_honk", 2.4f));
            }
        }

        private void PublishCleaningPrompt(bool force = false)
        {
            float ratio = _activeZone != null ? Mathf.Clamp01(_activeZone.Grid.CleanRatio) : 0f;
            int pct = Mathf.RoundToInt(ratio * 100f);
            if (!force && Mathf.Abs(pct - _lastReportedPercent) < 5) return;
            _lastReportedPercent = pct;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "prompt_clean_windshield", $"Mouse ({pct}%) · RMB / Esc: Salir"));
            OnProgressChanged?.Invoke(ratio);
        }

        private void Update()
        {
            if (!IsCleaning) return;
            if (_activeZone == null)
            {
                ForceCancel(honk: false);
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool exitActionPressed = _exitCleanAction != null && _exitCleanAction.enabled && _exitCleanAction.WasPressedThisFrame();
            bool exitFallbackPressed = (kb != null && kb.escapeKey.wasPressedThisFrame)
                                       || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            if (exitActionPressed || exitFallbackPressed)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) playerController?.SuppressPauseForCurrentFrame();
                ForceCancel(honk: false);
                return;
            }

            Vector2 delta = Vector2.zero;
            if (_scrubMoveAction != null && _scrubMoveAction.enabled)
            {
                delta = _scrubMoveAction.ReadValue<Vector2>();
            }
            else if (mouse != null)
            {
                delta = mouse.delta.ReadValue();
            }

            if (delta.sqrMagnitude > 0.01f)
            {
                float speedMult = ProgressionRuntime.GlobalWindshieldScrubMultiplier;
                _cursorU = Mathf.Clamp01(_cursorU + delta.x * scrubSensitivity * speedMult);
                _cursorV = Mathf.Clamp01(_cursorV + delta.y * scrubSensitivity * speedMult);
                _activeZone.Scrub(_cursorU, _cursorV);
                PublishCleaningPrompt();

                if (_activeZone.IsCleaned)
                {
                    CompleteCleaning();
                }
            }
        }

        private void CompleteCleaning()
        {
            var zone = _activeZone;
            _activeZone = null;
            _cleaningSessionActive = false;
            _lastReportedPercent = -1;
            _cleanMap?.Disable();
            _onFootMap?.Enable();
            if (playerController != null)
            {
                playerController.enabled = true;
                playerController.SetMovementLocked(false);
            }
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            float finalRatio = zone != null ? Mathf.Clamp01(zone.Grid.CleanRatio) : 1f;
            OnProgressChanged?.Invoke(finalRatio);

            if (zone == null) return;

            bool insulted = UnityEngine.Random.value < (insultChance * ProgressionRuntime.GlobalWindshieldInsultMultiplier);
            int cornerBonus = ProgressionRuntime.Instance != null && ProgressionRuntime.Instance.SkillTree != null
                ? ProgressionRuntime.Instance.SkillTree.Modifiers.TrafficLightTipBonus
                : 0;
            int tip = insulted ? 0 : ProgressionRuntime.ApplyTipModifiers(zone.BaseTip + (zone.AtTrafficLight ? 8 + cornerBonus : 0));

            if (tip > 0 && _wallet != null)
            {
                _wallet.AddMoney(tip, TransactionSource.WindshieldTip);
            }

            EventBus.Publish(new DriverBarkEvent(
                zone.transform.position + Vector3.up * 2.0f,
                "Barks_Strings",
                insulted ? "bark_windshield_insult" : "bark_windshield_tip",
                2.5f));

            EventBus.Publish(new WindshieldCleanedEvent(zone.CarId, tip, insulted, zone.AtTrafficLight));
        }

        private void HandleTrafficLightChanged(TrafficLightChangedEvent evt)
        {
            if (evt.Phase == TrafficLightPhase.Green && _activeZone != null && _activeZone.AtTrafficLight)
            {
                ForceCancel(honk: true);
            }
        }

        private void SubscribeTrafficEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<TrafficLightChangedEvent>(HandleTrafficLightChanged);
        }

        private void UnsubscribeTrafficEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<TrafficLightChangedEvent>(HandleTrafficLightChanged);
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _onFootMap = inputActions.FindActionMap("OnFoot", false);
            _cleanMap = inputActions.FindActionMap("WindshieldClean", false);
            _scrubMoveAction = _cleanMap?.FindAction("ScrubMove", false);
            _exitCleanAction = _cleanMap?.FindAction("ExitClean", false);
        }
    }
}
