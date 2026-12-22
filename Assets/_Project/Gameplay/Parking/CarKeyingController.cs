using UnityEngine;
using UnityEngine.InputSystem;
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

        private void Awake()
        {
            _fps = GetComponent<Player.FirstPersonController>();
            _cleaner = GetComponent<WindshieldCleaner>();
            BindInput();
        }

        private void OnDisable()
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
            if (playerCamera == null || (_fps != null && _fps.IsMovementLocked) || (_cleaner != null && _cleaner.IsCleaning))
            {
                if (_currentTarget != null)
                {
                    _currentTarget.TickHold(false, 0f);
                    _currentTarget = null;
                }
                return;
            }

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            CarKeyingInteractable hitKeyable = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                var candidate = hit.collider.GetComponentInParent<CarKeyingInteractable>();
                var car = candidate != null ? candidate.GetComponent<CarAIController>() : null;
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
                bool held = _crimeHoldAction != null && _crimeHoldAction.IsPressed();
                _currentTarget.TickHold(held, Time.deltaTime);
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
