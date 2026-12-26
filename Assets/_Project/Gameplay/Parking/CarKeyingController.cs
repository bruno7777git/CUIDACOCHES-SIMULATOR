using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    public class CarKeyingController : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float maxDistance = 3.5f;

        private InputAction _crimeHoldAction;
        private CarKeyingInteractable _currentTarget;
        private Player.FirstPersonController _fps;
        private WindshieldCleaner _cleaner;
        private SurvivalRuntime _survival;
        private Player.PlayerEquipmentState _boundEquipment;

        public bool ShouldYieldToLockpick
        {
            get
            {
                var equipment = _boundEquipment != null ? _boundEquipment : (_survival != null ? _survival.Equipment : null);
                return equipment != null && equipment.IsLockpickActive;
            }
        }

        public void BindEquipment(Player.PlayerEquipmentState equipment)
        {
            _boundEquipment = equipment;
        }

        /// <summary>Aplica el hold de rayado al auto apuntado salvo que la ganzua tenga prioridad.</summary>
        public bool ApplyHold(CarKeyingInteractable target, bool held, float deltaTime)
        {
            if (target == null) return false;
            if (ShouldYieldToLockpick)
            {
                target.TickHold(false, 0f);
                return false;
            }
            target.TickHold(held, deltaTime);
            return true;
        }

        private void Awake()
        {
            _fps = GetComponent<Player.FirstPersonController>();
            _cleaner = GetComponent<WindshieldCleaner>();
            _survival = GetComponent<SurvivalRuntime>();
            BindInput();
        }

        private void OnDisable()
        {
            ClearCurrentTarget();
        }

        private void OnDestroy()
        {
            ClearCurrentTarget();
        }

        private void ClearCurrentTarget()
        {
            if (_currentTarget != null)
            {
                _currentTarget.TickHold(false, 0f);
                _currentTarget = null;
            }
        }

        public void ConfigureRuntime(Camera cam, InputActionAsset actions)
        {
            playerCamera = cam;
            inputActions = actions;
            BindInput();
        }

        private void Update()
        {
            if (playerCamera == null || (_fps != null && _fps.IsMovementLocked) || (_cleaner != null && _cleaner.IsCleaning) || ShouldYieldToLockpick)
            {
                ClearCurrentTarget();
                return;
            }

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            CarKeyingInteractable hitKeyable = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                var candidate = hit.collider.GetComponentInParent<CarKeyingInteractable>();
                var car = candidate != null ? candidate.GetComponentInParent<CarAIController>() : null;
                if (candidate != null && !candidate.IsScratched && car != null && car.State == CarState.Parked)
                {
                    hitKeyable = candidate;
                }
            }

            if (_currentTarget != null && _currentTarget != hitKeyable)
            {
                _currentTarget.TickHold(false, Time.deltaTime);
            }

            _currentTarget = hitKeyable;
            if (_currentTarget != null)
            {
                bool actionHeld = _crimeHoldAction != null && _crimeHoldAction.enabled && _crimeHoldAction.IsPressed();
                bool fallbackHeld = Keyboard.current != null && Keyboard.current.fKey.isPressed;
                ApplyHold(_currentTarget, actionHeld || fallbackHeld, Time.deltaTime);
            }
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false);
            _crimeHoldAction = map?.FindAction("ContextCrime", false);
        }
    }
}
