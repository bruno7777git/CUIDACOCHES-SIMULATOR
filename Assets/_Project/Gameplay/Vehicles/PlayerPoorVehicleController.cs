using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Gameplay.Vehicles
{
    public class PlayerPoorVehicleController : MonoBehaviour, IInteractable
    {
        [SerializeField] private PlayerVehicleSO vehicleData;
        [SerializeField] private Transform seatPoint;
        [SerializeField] private Transform dismountPoint;
        [SerializeField] private float turnSpeed = 90f;
        [SerializeField] private bool isOwned = true;

        private FirstPersonController _fps;
        private CharacterController _riderController;
        private Transform _rider;

        public PoorVehicleState State { get; private set; }
        public bool IsMounted { get; private set; }
        public bool IsOwned => isOwned;
        public string VehicleId => vehicleData != null ? vehicleData.Id : gameObject.name;
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_mount_vehicle";
        public string KeyHint => "E";
        public bool CanInteract => vehicleData != null;

        private void Awake()
        {
            EnsureState();
        }

        public void Configure(PlayerVehicleSO data, Transform seat = null, Transform dismount = null)
        {
            vehicleData = data;
            if (seat != null) seatPoint = seat;
            if (dismount != null) dismountPoint = dismount;
            EnsureState();
        }

        private void EnsureState()
        {
            if (State == null || State.Data != vehicleData)
            {
                State = new PoorVehicleState(vehicleData);
            }
        }

        public void SetOwned(bool owned)
        {
            isOwned = owned;
        }

        public void Interact(GameObject interactor)
        {
            if (IsMounted)
            {
                Dismount();
            }
            else
            {
                Mount(interactor != null ? interactor.transform : null);
            }
        }

        public void Mount(Transform rider)
        {
            if (IsMounted || rider == null || vehicleData == null) return;
            EnsureState();

            _rider = rider;
            _fps = rider.GetComponent<FirstPersonController>();
            _riderController = rider.GetComponent<CharacterController>();
            if (_fps != null)
            {
                _fps.SetMovementLocked(true);
                _fps.SetLookWhileMovementLocked(true);
            }
            if (_riderController != null) _riderController.enabled = false;

            rider.SetParent(transform);
            rider.position = seatPoint != null ? seatPoint.position : transform.position + Vector3.up * 0.5f;
            IsMounted = true;

            if (State.UsesFuel)
            {
                bool started = State.TryStartKick(new System.Random());
                if (!started)
                {
                    string key = State.Fuel01 <= 0f ? "toast_vehicle_no_fuel" : null;
                    EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, key));
                }
            }
        }

        public void Dismount()
        {
            if (!IsMounted) return;
            if (_rider != null)
            {
                _rider.SetParent(null);
                _rider.position = dismountPoint != null
                    ? dismountPoint.position
                    : transform.position + transform.right * 1.4f + Vector3.up * 0.2f;
            }
            if (_riderController != null) _riderController.enabled = true;
            if (_fps != null)
            {
                _fps.SetLookWhileMovementLocked(false);
                _fps.SetMovementLocked(false);
            }

            IsMounted = false;
            _rider = null;
            _riderController = null;
            _fps = null;
        }

        public bool TryRefuel(InventoryBag bag, ItemSO fuelCanItem)
        {
            EnsureState();
            if (State == null || !State.RefillWithFuelCan(bag, fuelCanItem)) return false;
            EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_vehicle_fuel_refilled"));
            return true;
        }

        private void Update()
        {
            if (!IsMounted || State == null || State.Data == null) return;

            var kb = Keyboard.current;
            float throttle = 0f;
            float steer = 0f;
            if (kb != null)
            {
                throttle = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                steer = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            }

            float speed = State.Step(Time.deltaTime, throttle);
            transform.Rotate(0f, steer * turnSpeed * Time.deltaTime, 0f);
            transform.position += transform.forward * (speed * Time.deltaTime)
                + transform.right * (State.LateralDrift * Time.deltaTime);

            if (State.TrippedThisStep)
            {
                EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_vehicle_tripped"));
            }
        }
    }
}
