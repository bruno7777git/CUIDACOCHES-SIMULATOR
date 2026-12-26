using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Gameplay.Crime
{
    /// <summary>
    /// Implementacion jugable del minijuego de ganzua: consume el Action Map LockpickMinigame
    /// (PinStrike / Cancel) con fallback directo de Mouse/Keyboard, bloquea temporalmente
    /// movimiento y pausa, y expone el resultado para el HUD y el VehicleBreakInController.
    /// </summary>
    public class SimpleLockpickMinigame : MonoBehaviour, IVehicleLockpickMinigame
    {
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private FirstPersonController firstPersonController;
        [SerializeField] private string neighborhoodId = "urbano";
        [SerializeField] private float speedPerSec = LockpickMinigameLogic.DefaultSpeedPerSec;

        private InputActionMap _actionMap;
        private InputAction _strikeAction;
        private InputAction _cancelAction;
        private Action _onSuccess;
        private Action _onFail;

        private FirstPersonController _lockedFps;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;
        private bool _fpsStateCaptured;
        private int _openedFrame = -1;
        private int _lastHandledInputFrame = -1;
        private bool _prisonEventSubscribed;

        public static SimpleLockpickMinigame ActiveInstance { get; private set; }

        public LockpickMinigameLogic Logic { get; private set; }
        public bool IsActive { get; private set; }
        public string ActiveCarId { get; private set; } = string.Empty;
        public LockpickStrikeResult LastResult { get; private set; }
        public event Action<LockpickStrikeResult> OnStrikeResolved;
        public event Action OnCancelled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveInstance = null;
        }

        private void ClearActiveInstanceIfSelf()
        {
            if (ActiveInstance == this) ActiveInstance = null;
        }

        private void SubscribePrisonEvent()
        {
            if (_prisonEventSubscribed) return;
            _prisonEventSubscribed = true;
            EventBus.Subscribe<PrisonEnteredEvent>(HandlePrisonEntered);
        }

        private void UnsubscribePrisonEvent()
        {
            if (!_prisonEventSubscribed) return;
            _prisonEventSubscribed = false;
            EventBus.Unsubscribe<PrisonEnteredEvent>(HandlePrisonEntered);
        }

        private void HandlePrisonEntered(PrisonEnteredEvent evt)
        {
            if (IsActive) CancelLockpick();
        }

        public void Configure(InputActionAsset actions)
        {
            inputActions = actions;
            BindInput();
        }

        public void SetFirstPersonController(FirstPersonController fps)
        {
            firstPersonController = fps;
        }

        public void SetNeighborhood(string id)
        {
            neighborhoodId = string.IsNullOrEmpty(id) ? "urbano" : id;
        }

        private void Start()
        {
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
        }

        private void Awake()
        {
            BindInput();
        }

        private void OnEnable()
        {
            SubscribePrisonEvent();
        }

        private void OnDisable()
        {
            UnsubscribePrisonEvent();
            CleanupWithoutCallbacks();
        }

        private void OnDestroy()
        {
            UnsubscribePrisonEvent();
            CleanupWithoutCallbacks();
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _actionMap = inputActions.FindActionMap("LockpickMinigame", false);
            _strikeAction = _actionMap?.FindAction("PinStrike", false);
            _cancelAction = _actionMap?.FindAction("Cancel", false);
        }

        private void CaptureAndLockPlayer()
        {
            if (_fpsStateCaptured) return;
            var fps = firstPersonController != null
                ? firstPersonController
                : (GetComponent<FirstPersonController>() ?? FindAnyObjectByType<FirstPersonController>());
            if (fps == null) return;

            _lockedFps = fps;
            _savedMovementLocked = fps.IsMovementLocked;
            _savedPauseSuppressed = fps.IsPauseSuppressed;
            _fpsStateCaptured = true;
            fps.SetMovementLocked(true);
            fps.SetPauseSuppressed(true);
        }

        private void RestorePlayer()
        {
            if (!_fpsStateCaptured) return;
            var fps = _lockedFps;
            bool movementLocked = _savedMovementLocked;
            bool pauseSuppressed = _savedPauseSuppressed;
            _lockedFps = null;
            _fpsStateCaptured = false;

            if (fps != null)
            {
                fps.SetPauseSuppressed(pauseSuppressed);
                fps.SetMovementLocked(movementLocked);
            }
        }

        private void CleanupWithoutCallbacks()
        {
            IsActive = false;
            ClearActiveInstanceIfSelf();
            Logic = null;
            _onSuccess = null;
            _onFail = null;
            _actionMap?.Disable();
            RestorePlayer();
        }

        public void StartLockpick(string carId, Action onSuccess, Action onFail)
        {
            StartLockpickForNeighborhood(carId, neighborhoodId, onSuccess, onFail);
        }

        public void StartLockpickForNeighborhood(string carId, string id, Action onSuccess, Action onFail)
        {
            if (IsActive)
            {
                CancelLockpick();
            }

            neighborhoodId = string.IsNullOrEmpty(id) ? "urbano" : id;
            ActiveCarId = carId ?? string.Empty;
            _onSuccess = onSuccess;
            _onFail = onFail;
            float width = LockpickMinigameLogic.GetGreenZoneWidth(neighborhoodId);
            Logic = new LockpickMinigameLogic(LockpickMinigameLogic.DefaultPinsRequired, width, speedPerSec);

            // Arranca cerca del borde de la zona verde para eliminar esperas muertas al abrir,
            // manteniendose estrictamente fuera de la zona en el frame 0 (compatibilidad tests).
            float greenLeftEdge = Logic.GreenZoneCenter01 - Logic.GreenZoneWidth01 * 0.5f;
            float startPointer = Mathf.Max(0.05f, greenLeftEdge - UnityEngine.Random.Range(0.06f, 0.14f));
            Logic.StartFromPosition(startPointer);

            LastResult = default;
            _openedFrame = Time.frameCount;
            _lastHandledInputFrame = -1;
            IsActive = true;
            ActiveInstance = this;
            SubscribePrisonEvent();
            CaptureAndLockPlayer();
            _actionMap?.Enable();
        }

        public LockpickStrikeResult TryStrikePin()
        {
            if (!IsActive || Logic == null) return default;
            var result = Logic.TryStrikePin();
            LastResult = result;

            if (result.Success && !result.Completed)
            {
                Logic.RandomizeNextPinZoneAhead(UnityEngine.Random.value);
            }

            Action cb = null;
            if (result.Completed || result.Failed)
            {
                cb = result.Completed ? _onSuccess : _onFail;
                _onSuccess = null;
                _onFail = null;
                IsActive = false;
                ClearActiveInstanceIfSelf();
                _actionMap?.Disable();
                RestorePlayer();
            }

            OnStrikeResolved?.Invoke(result);
            cb?.Invoke();
            return result;
        }

        public void CancelLockpick()
        {
            bool wasActive = IsActive;
            IsActive = false;
            ClearActiveInstanceIfSelf();
            Logic = null;
            _onSuccess = null;
            _onFail = null;
            _actionMap?.Disable();
            RestorePlayer();
            if (wasActive)
            {
                OnCancelled?.Invoke();
            }
        }

        /// <summary>
        /// Procesa la entrada de un frame especifico ignorando el frame en que se abrio
        /// y evitando doble disparo dentro del mismo frame.
        /// </summary>
        public bool ProcessFrameInput(bool strikePressed, bool cancelPressed, int currentFrame)
        {
            if (!IsActive || Logic == null) return false;
            if (currentFrame <= _openedFrame) return false;
            if (currentFrame == _lastHandledInputFrame) return false;

            if (strikePressed)
            {
                _lastHandledInputFrame = currentFrame;
                TryStrikePin();
                return true;
            }

            if (cancelPressed)
            {
                _lastHandledInputFrame = currentFrame;
                var fps = _lockedFps != null
                    ? _lockedFps
                    : (firstPersonController != null ? firstPersonController : GetComponent<FirstPersonController>());
                fps?.SuppressPauseForCurrentFrame();
                CancelLockpick();
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (!IsActive || Logic == null) return;
            Logic.Tick(Time.deltaTime);

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            bool actionStrike = _strikeAction != null && _strikeAction.enabled && _strikeAction.WasPressedThisFrame();
            bool fallbackStrike = (mouse != null && mouse.leftButton.wasPressedThisFrame)
                                  || (kb != null && kb.spaceKey.wasPressedThisFrame);
            bool strikePressed = actionStrike || fallbackStrike;

            bool actionCancel = _cancelAction != null && _cancelAction.enabled && _cancelAction.WasPressedThisFrame();
            bool fallbackCancel = (kb != null && kb.escapeKey.wasPressedThisFrame)
                                  || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            bool cancelPressed = actionCancel || fallbackCancel;

            ProcessFrameInput(strikePressed, cancelPressed, Time.frameCount);
        }
    }
}
