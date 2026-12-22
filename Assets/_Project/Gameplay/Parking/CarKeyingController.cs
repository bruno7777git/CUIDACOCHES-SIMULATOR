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

        private void Awake()
        {
            BindInput();
        }

        public void ConfigureRuntime(Camera cam, InputActionAsset actions)
        {
            playerCamera = cam;
            inputActions = actions;
            BindInput();
        }

        private void Update()
        {
            if (playerCamera == null) return;

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            CarKeyingInteractable hitKeyable = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                var candidate = hit.collider.GetComponentInParent<CarKeyingInteractable>();
                var car = candidate != null ? candidate.GetComponent<CarAIController>() : null;
                if (candidate != null && !candidate.IsScratched && (car == null || car.State == CarState.Parked))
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
