using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;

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
        private SurvivalRuntime _riderSurvival;
        private Transform _rider;
        private bool _fuelEmptyNotified;
        private int _mountedFrame = -1;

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

        private void OnEnable()
        {
            EventBus.Subscribe<PrisonEnteredEvent>(HandlePrisonEntered);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PrisonEnteredEvent>(HandlePrisonEntered);
            if (IsMounted) Dismount();
        }

        private void HandlePrisonEntered(PrisonEnteredEvent evt)
        {
            if (IsMounted) Dismount();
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
            if (IsMountBlockedByConflictingActivity()) return;
            EnsureState();

            _rider = rider;
            _fps = rider.GetComponent<FirstPersonController>();
            _riderController = rider.GetComponent<CharacterController>();
            _riderSurvival = rider.GetComponent<SurvivalRuntime>();
            if (_fps != null)
            {
                _fps.SetMovementLocked(true);
                _fps.SetLookWhileMovementLocked(true);
            }
            if (_riderController != null) _riderController.enabled = false;

            rider.SetParent(transform);
            rider.position = seatPoint != null ? seatPoint.position : transform.position + Vector3.up * 0.5f;
            IsMounted = true;
            _mountedFrame = Time.frameCount;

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

        private bool IsMountBlockedByConflictingActivity()
        {
            // No se monta durante guía manual, limpieza de parabrisas, valet ni estacionamiento externo.
            var guide = FindAnyObjectByType<ParkingGuideController>();
            if (guide != null && guide.IsBusy) return true;
            var cleaner = FindAnyObjectByType<WindshieldCleaner>();
            if (cleaner != null && cleaner.IsCleaning) return true;
            var valet = FindAnyObjectByType<ValetDriveController>();
            if (valet != null && valet.IsDriving) return true;
            var externalPark = FindAnyObjectByType<ExternalFirstPersonParkController>();
            if (externalPark != null && externalPark.IsActive) return true;
            return false;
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
            _riderSurvival = null;
        }

        public bool TryRefuel(InventoryBag bag, ItemSO fuelCanItem)
        {
            EnsureState();
            if (State == null || !State.RefillWithFuelCan(bag, fuelCanItem)) return false;
            _fuelEmptyNotified = false;
            EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_vehicle_fuel_refilled"));
            return true;
        }

        public bool TryRefuelFromInventory(InventoryBag bag)
        {
            EnsureState();
            if (State == null || bag == null || !State.UsesFuel) return false;
            var slots = bag.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var item = slots[i].Item;
                if (item == null || item.Id != "fuel_can" || slots[i].Count <= 0) continue;
                if (TryRefuel(bag, item)) return true;
            }
            return false;
        }

        public bool StoreFirstInventoryItem()
        {
            EnsureState();
            if (_riderSurvival == null || State == null || State.Trunk == null || _riderSurvival.Inventory == null) return false;
            var inventory = _riderSurvival.Inventory;
            var slots = inventory.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var item = slots[i].Item;
                if (item == null || slots[i].Count <= 0) continue;
                if (!State.Trunk.TryAdd(item, 1))
                {
                    EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_trunk_full"));
                    return false;
                }
                slots[i].Count--;
                if (slots[i].Count <= 0) slots[i].Item = null;
                EventBus.Publish(new InventoryChangedEvent(inventory.OccupiedSlots, inventory.TotalSlots));
                EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_trunk_stored"));
                return true;
            }
            return false;
        }

        public bool TakeFirstTrunkItem()
        {
            EnsureState();
            if (_riderSurvival == null || State == null || State.Trunk == null || _riderSurvival.Inventory == null) return false;
            var trunk = State.Trunk;
            var inventory = _riderSurvival.Inventory;
            var slots = trunk.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var item = slots[i].Item;
                if (item == null || slots[i].Count <= 0) continue;
                if (!inventory.TryAdd(item, 1))
                {
                    EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_inventory_full"));
                    return false;
                }
                slots[i].Count--;
                if (slots[i].Count <= 0) slots[i].Item = null;
                EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_trunk_taken"));
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!IsMounted || State == null || State.Data == null) return;

            var kb = Keyboard.current;
            float throttle = 0f;
            float steer = 0f;
            if (kb != null)
            {
                if (Time.frameCount > _mountedFrame && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                {
                    if (kb.escapeKey.wasPressedThisFrame) _fps?.SuppressPauseForCurrentFrame();
                    Dismount();
                    return;
                }
                if (State.UsesFuel && !State.IsEngineRunning && kb.spaceKey.wasPressedThisFrame)
                {
                    bool started = State.TryStartKick(new System.Random());
                    if (!started)
                    {
                        string key = State.Fuel01 <= 0f ? "toast_vehicle_no_fuel" : null;
                        EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, key));
                    }
                }
                throttle = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                steer = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                if (kb.rKey.wasPressedThisFrame && _riderSurvival != null)
                {
                    TryRefuelFromInventory(_riderSurvival.Inventory);
                }
                if (State.Trunk != null)
                {
                    if (kb.qKey.wasPressedThisFrame) StoreFirstInventoryItem();
                    if (kb.zKey.wasPressedThisFrame) TakeFirstTrunkItem();
                }
            }

            TickMovement(throttle, steer, Time.deltaTime);
        }

        public void TickMovement(float throttle, float steer, float deltaTime, bool? overrideRoughTerrain = null)
        {
            if (State == null || State.Data == null || deltaTime <= 0f) return;

            bool rough = overrideRoughTerrain ?? (vehicleData.VehicleType == PoorVehicleType.Skateboard && IsOnRoughTerrain());
            float speed = State.Step(deltaTime, throttle, rough);
            if (State.UsesFuel && throttle != 0f && State.Fuel01 <= 0f && !_fuelEmptyNotified)
            {
                _fuelEmptyNotified = true;
                EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_vehicle_no_fuel"));
            }

            if (State.TrippedThisStep)
            {
                EventBus.Publish(new PoorVehicleStateEvent(VehicleId, vehicleData.VehicleType, State.Fuel01, "toast_vehicle_tripped"));
                if (IsMounted) Dismount();
                return;
            }

            transform.Rotate(0f, steer * turnSpeed * deltaTime, 0f);
            Vector3 delta = transform.forward * (speed * deltaTime) + transform.right * (State.LateralDrift * deltaTime);
            if (delta.sqrMagnitude > 0.000001f && !IsBlockedByCollider(delta))
            {
                transform.position += delta;
            }
        }

        private bool IsBlockedByCollider(Vector3 delta)
        {
            float dist = delta.magnitude;
            if (dist <= 0.0001f) return false;
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            var hits = Physics.SphereCastAll(origin, 0.35f, delta.normalized, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null) continue;
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                if (_rider != null && (hit.transform == _rider || hit.transform.IsChildOf(_rider))) continue;
                return true;
            }
            return false;
        }

        private bool IsOnRoughTerrain()
        {
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 2.0f, ~0, QueryTriggerInteraction.Ignore);
            bool foundGround = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null) continue;
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                if (_rider != null && (hit.transform == _rider || hit.transform.IsChildOf(_rider))) continue;
                foundGround = true;
                string nameLower = hit.collider.gameObject.name.ToLowerInvariant();
                if (nameLower.Contains("rough") || nameLower.Contains("dirt") || nameLower.Contains("grass") ||
                    nameLower.Contains("cobble") || nameLower.Contains("gravel") || nameLower.Contains("park") ||
                    nameLower.Contains("terrain") || nameLower.Contains("tierra") || nameLower.Contains("pasto"))
                {
                    return true;
                }
            }
            // If no ground collider exists (e.g. off-road or isolated test), treat as rough terrain
            return !foundGround;
        }
    }
}
