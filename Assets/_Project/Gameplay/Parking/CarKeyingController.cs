using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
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
        private ParkingGuideController _guide;
        private ExternalFirstPersonParkController _externalPark;
        private ValetDriveController _valet;
        private bool _showingPrompt;
        private string _lastPromptHint;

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
            HidePrompt();
        }

        public void ConfigureRuntime(Camera cam, InputActionAsset actions)
        {
            playerCamera = cam;
            inputActions = actions;
            BindInput();
        }

        private void Update()
        {
            if (_fps == null) _fps = GetComponent<Player.FirstPersonController>();
            if (_cleaner == null) _cleaner = GetComponent<WindshieldCleaner>();
            if (_survival == null) _survival = GetComponent<SurvivalRuntime>();

            if (playerCamera == null || IsBlockedByConflictingActivity())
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
                if (_currentTarget.IsScratched)
                {
                    HidePrompt();
                }
                else
                {
                    PublishKeyingPrompt();
                }
            }
            else
            {
                HidePrompt();
            }
        }

        private bool IsBlockedByConflictingActivity()
        {
            if (_fps != null && _fps.IsMovementLocked) return true;
            if (_cleaner != null && _cleaner.IsCleaning) return true;
            if (ShouldYieldToLockpick) return true;
            if (_guide == null) _guide = FindAnyObjectByType<ParkingGuideController>();
            if (_guide != null && _guide.IsBusy) return true;
            if (_externalPark == null) _externalPark = FindAnyObjectByType<ExternalFirstPersonParkController>();
            if (_externalPark != null && _externalPark.IsActive) return true;
            if (_valet == null) _valet = GetComponent<ValetDriveController>();
            if (_valet != null && _valet.IsDriving) return true;
            return false;
        }

        private void PublishKeyingPrompt()
        {
            if (_currentTarget == null)
            {
                HidePrompt();
                return;
            }

            int pct = Mathf.RoundToInt(Mathf.Clamp01(_currentTarget.Progress01) * 100f);
            string hint = pct > 0 ? $"{pct}%" : string.Empty;
            if (_showingPrompt && _lastPromptHint == hint) return;

            _showingPrompt = true;
            _lastPromptHint = hint;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "prompt_scratch_car", hint));
        }

        private void HidePrompt()
        {
            if (!_showingPrompt) return;
            _showingPrompt = false;
            _lastPromptHint = null;
            // Durante la guía manual el prompt visible es el de la guía: no lo ocultamos.
            if (_guide != null && _guide.IsBusy) return;
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false);
            _crimeHoldAction = map?.FindAction("ContextCrime", false);
        }
    }
}
