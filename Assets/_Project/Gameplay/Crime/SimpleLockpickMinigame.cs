using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Interfaces;

namespace Cuidacoches.Gameplay.Crime
{
    /// <summary>
    /// Implementacion jugable del minijuego de ganzua: consume el Action Map LockpickMinigame
    /// (PinStrike / Cancel) y expone el resultado para el HUD y el VehicleBreakInController.
    /// </summary>
    public class SimpleLockpickMinigame : MonoBehaviour, IVehicleLockpickMinigame
    {
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string neighborhoodId = "urbano";
        [SerializeField] private float speedPerSec = LockpickMinigameLogic.DefaultSpeedPerSec;

        private InputActionMap _actionMap;
        private InputAction _strikeAction;
        private InputAction _cancelAction;
        private Action _onSuccess;
        private Action _onFail;

        public LockpickMinigameLogic Logic { get; private set; }
        public bool IsActive { get; private set; }
        public string ActiveCarId { get; private set; } = string.Empty;
        public LockpickStrikeResult LastResult { get; private set; }
        public event Action<LockpickStrikeResult> OnStrikeResolved;

        public void Configure(InputActionAsset actions)
        {
            inputActions = actions;
            BindInput();
        }

        public void SetNeighborhood(string id)
        {
            neighborhoodId = string.IsNullOrEmpty(id) ? "urbano" : id;
        }

        private void Awake()
        {
            BindInput();
        }

        private void OnDisable()
        {
            _actionMap?.Disable();
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _actionMap = inputActions.FindActionMap("LockpickMinigame", false);
            _strikeAction = _actionMap?.FindAction("PinStrike", false);
            _cancelAction = _actionMap?.FindAction("Cancel", false);
        }

        public void StartLockpick(string carId, Action onSuccess, Action onFail)
        {
            StartLockpickForNeighborhood(carId, neighborhoodId, onSuccess, onFail);
        }

        public void StartLockpickForNeighborhood(string carId, string id, Action onSuccess, Action onFail)
        {
            neighborhoodId = string.IsNullOrEmpty(id) ? "urbano" : id;
            ActiveCarId = carId ?? string.Empty;
            _onSuccess = onSuccess;
            _onFail = onFail;
            float width = LockpickMinigameLogic.GetGreenZoneWidth(neighborhoodId);
            Logic = new LockpickMinigameLogic(LockpickMinigameLogic.DefaultPinsRequired, width, speedPerSec);
            LastResult = default;
            IsActive = true;
            _actionMap?.Enable();
        }

        public LockpickStrikeResult TryStrikePin()
        {
            if (!IsActive || Logic == null) return default;
            var result = Logic.TryStrikePin();
            LastResult = result;
            OnStrikeResolved?.Invoke(result);
            if (result.Completed)
            {
                IsActive = false;
                _actionMap?.Disable();
                var cb = _onSuccess;
                _onSuccess = null;
                _onFail = null;
                cb?.Invoke();
            }
            else if (result.Failed)
            {
                IsActive = false;
                _actionMap?.Disable();
                var cb = _onFail;
                _onSuccess = null;
                _onFail = null;
                cb?.Invoke();
            }
            return result;
        }

        public void CancelLockpick()
        {
            IsActive = false;
            Logic = null;
            _onSuccess = null;
            _onFail = null;
            _actionMap?.Disable();
        }

        private void Update()
        {
            if (!IsActive || Logic == null) return;
            Logic.Tick(Time.deltaTime);
            if (_strikeAction != null && _strikeAction.WasPressedThisFrame())
            {
                TryStrikePin();
            }
            else if (_cancelAction != null && _cancelAction.WasPressedThisFrame())
            {
                CancelLockpick();
            }
        }
    }
}
