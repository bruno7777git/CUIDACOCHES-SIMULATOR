using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Combat
{
    public class MeleeCombatController : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private WeaponSO equippedWeapon;
        [SerializeField] private float attackCooldown = 0.35f;
        [SerializeField] private float heavyChargeThreshold = 0.35f;

        private FirstPersonController _fps;
        private ValetDriveController _valet;
        private WindshieldCleaner _cleaner;
        private ParkingGuideController _guide;
        private ExternalFirstPersonParkController _extPark;
        private CarExitGuideController _exitGuide;
        private ParkingDispatchController _dispatch;
        private SurvivalRuntime _survival;
        private InputAction _primaryAction;
        private InputAction _secondaryAction;
        private InputAction _shoveAction;
        private float _cooldownTimer;
        private float _holdTimer;
        private bool _isHoldingPrimary;
        private int _weaponDurability;
        private PlayerEquipmentState _equipment;
        private ItemSO _trackedWeaponItem;
        private PedestrianMuggingController _muggingController;
        private VehicleBreakInController _vehicleBreakIn;

        private PedestrianMuggingController MuggingController
        {
            get
            {
                if (_muggingController == null) _muggingController = GetComponent<PedestrianMuggingController>();
                return _muggingController;
            }
        }

        public bool IsBlocking { get; private set; }
        public WeaponSO EquippedWeapon => equippedWeapon;
        public PlayerEquipmentState Equipment => _equipment;

        public void BindEquipment(PlayerEquipmentState equipment)
        {
            _equipment = equipment;
            _trackedWeaponItem = null;
        }

        public float GetCurrentDamage(bool isHeavy)
        {
            ItemSO item = ResolveWeaponItem();
            if (item is WeaponSO weapon)
            {
                return isHeavy ? weapon.DamageHeavy : weapon.DamageLight;
            }
            if (item != null && item.Category == ItemCategory.Weapon)
            {
                float baseDamage = item.WeaponDamage > 0f ? item.WeaponDamage : 8f;
                return isHeavy ? baseDamage * 1.6f : baseDamage;
            }
            return isHeavy ? 18f : 8f;
        }

        public float GetCurrentRange()
        {
            ItemSO item = ResolveWeaponItem();
            if (item is WeaponSO weapon) return weapon.RangeMeters;
            if (item != null && item.Category == ItemCategory.Weapon)
            {
                return item.WeaponRange > 0f ? item.WeaponRange : 2.1f;
            }
            return 2.1f;
        }

        private ItemSO ResolveWeaponItem()
        {
            if (_equipment != null && _equipment.HasWeaponEquipped)
            {
                return _equipment.GetEquippedWeapon();
            }
            return equippedWeapon;
        }

        private void Awake()
        {
            _fps = GetComponent<FirstPersonController>();
            _valet = GetComponent<ValetDriveController>();
            _cleaner = GetComponent<WindshieldCleaner>();
            _survival = GetComponent<SurvivalRuntime>();
            _vehicleBreakIn = GetComponent<VehicleBreakInController>();
            if (equippedWeapon != null) _weaponDurability = equippedWeapon.MaxDurability;
            BindInput();
        }

        public void Configure(Camera cam, InputActionAsset actions, WeaponSO defaultWeapon = null)
        {
            playerCamera = cam;
            inputActions = actions;
            if (defaultWeapon != null)
            {
                equippedWeapon = defaultWeapon;
                _weaponDurability = defaultWeapon.MaxDurability;
            }
            BindInput();
        }

        public void EquipWeapon(WeaponSO weapon)
        {
            equippedWeapon = weapon;
            _weaponDurability = weapon != null ? weapon.MaxDurability : 0;
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false);
            if (map == null) return;
            _primaryAction = map.FindAction("PrimaryAction", false);
            _secondaryAction = map.FindAction("SecondaryAction", false);
            _shoveAction = map.FindAction("ContextCrime", false);
        }

        private void Update()
        {
            if (_cooldownTimer > 0f) _cooldownTimer -= Time.deltaTime;

            if (_guide == null) _guide = FindAnyObjectByType<ParkingGuideController>();
            if (_extPark == null) _extPark = FindAnyObjectByType<ExternalFirstPersonParkController>();
            if (_exitGuide == null) _exitGuide = FindAnyObjectByType<CarExitGuideController>();
            if (_dispatch == null) _dispatch = GetComponent<ParkingDispatchController>() ?? FindAnyObjectByType<ParkingDispatchController>();
            if (_vehicleBreakIn == null) _vehicleBreakIn = GetComponent<VehicleBreakInController>();

            bool blocked = playerCamera == null ||
                           (_fps != null && _fps.IsMovementLocked) ||
                           (_valet != null && _valet.IsDriving) ||
                           (_cleaner != null && _cleaner.IsCleaning) ||
                           (_guide != null && _guide.IsBusy) ||
                           (_exitGuide != null && _exitGuide.IsGuiding) ||
                           (_dispatch != null && _dispatch.IsHoveringSelectableCar) ||
                           (_extPark != null && _extPark.IsActive);
            if (blocked)
            {
                IsBlocking = false;
                _isHoldingPrimary = false;
                _holdTimer = 0f;
                return;
            }

            IsBlocking = _secondaryAction != null && _secondaryAction.IsPressed();

            if (_primaryAction != null && _primaryAction.WasPressedThisFrame())
            {
                _isHoldingPrimary = true;
                _holdTimer = 0f;
            }
            if (_isHoldingPrimary && _primaryAction != null && _primaryAction.IsPressed())
            {
                _holdTimer += Time.deltaTime;
            }
            if (_isHoldingPrimary && _primaryAction != null && _primaryAction.WasReleasedThisFrame())
            {
                bool isHeavy = _holdTimer >= heavyChargeThreshold;
                _isHoldingPrimary = false;
                _holdTimer = 0f;
                TryStrike(isHeavy, isShove: false);
            }

            if (_shoveAction != null && _shoveAction.WasPressedThisFrame() && !IsLockpickOrBreakInActive())
            {
                TryContextAction();
            }
        }

        private bool IsLockpickOrBreakInActive()
        {
            bool lockpickActive = _equipment != null && _equipment.IsLockpickActive;
            if (!lockpickActive && _survival != null && _survival.Equipment != null)
            {
                lockpickActive = _survival.Equipment.IsLockpickActive;
            }
            if (lockpickActive) return true;
            return _vehicleBreakIn != null && (_vehicleBreakIn.IsLockpicking || _vehicleBreakIn.IsInInterior);
        }

        /// <summary>
        /// Desambigua la tecla F: con arma equipada frente a un civil no hostil ejecuta Asalto;
        /// en cualquier otro caso cae al empujon normal de V1.
        /// </summary>
        public bool TryContextAction()
        {
            // Con la ganzúa activa o un forzado de auto en curso, F pertenece a ese flujo.
            if (IsLockpickOrBreakInActive()) return false;
            var mugging = MuggingController;
            if (mugging != null && mugging.TryMugFromAim()) return true;
            return TryStrike(isHeavy: false, isShove: true);
        }

        public bool TryStrike(bool isHeavy, bool isShove)
        {
            if (_cooldownTimer > 0f || playerCamera == null) return false;
            if (_survival != null && _survival.Survival != null && _survival.Survival.Stamina <= 0.1f) return false;
            float range = GetCurrentRange();
            if (isShove) range = 1.9f;

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, range, ~0, QueryTriggerInteraction.Ignore))
            {
                _cooldownTimer = attackCooldown * 0.6f;
                return false;
            }

            var target = hit.collider.GetComponentInParent<Damageable>();
            if (target == null || target.gameObject == gameObject || target.State.IsKnockedOut) return false;

            _cooldownTimer = isHeavy ? attackCooldown * 1.4f : attackCooldown;

            if (_survival != null && _survival.Survival != null)
            {
                float stamCost = isHeavy ? 16f : 8f;
                _survival.Survival.Stamina = Mathf.Max(0f, _survival.Survival.Stamina - stamCost);
            }

            MeleeHitResult result = isShove
                ? new MeleeHitResult(2f, 6.5f, _weaponDurability, false, 0.6f)
                : ComputeEquippedHit(isHeavy, target.IsBlocking);

            _weaponDurability = result.NextDurability;
            Vector3 pushDir = (target.transform.position - transform.position).normalized;
            float traitMultiplier = StartingTraitApplier.AppliedMeleeMultiplier;

            bool legitimateDefense = target.EntityId == "robber_store";
            var activeThief = target.GetComponent<CarThiefAI>();
            if (activeThief != null && (activeThief.IsDefenseTarget || activeThief.IsActivelyRobbing)) legitimateDefense = true;
            if (!legitimateDefense)
            {
                var defenseSystem = FindAnyObjectByType<CarTheftDefenseSystem>();
                var brain = target.GetComponent<NpcBrain>();
                if (defenseSystem != null && defenseSystem.IsLegitimateDefenseTarget(brain)) legitimateDefense = true;
            }

            float effectMeleeMult = _survival != null && _survival.Effects != null ? _survival.Effects.MeleeDamageMultiplier : 1f;
            target.TakeDamage(
                result.Damage * ProgressionRuntime.GlobalMeleeDamageMultiplier * traitMultiplier * effectMeleeMult,
                "Player",
                pushDir,
                result.Knockback,
                result.StunSeconds,
                ignoreBlockReduction: !isShove);

            if (!legitimateDefense)
            {
                CrimeType crime = target.Role switch
                {
                    NpcRole.Police => CrimeType.PoliceAssault,
                    NpcRole.Pedestrian => CrimeType.CivilianAssault,
                    NpcRole.Shopkeeper => CrimeType.CivilianAssault,
                    _ => CrimeType.Assault
                };
                bool masked = _equipment != null && _equipment.IsMasked;
                EventBus.Publish(new CrimeCommittedEvent(crime, target.transform.position, "Player", 14f, masked));
            }

            if (result.WeaponBroken)
            {
                if (_equipment != null && _equipment.HasWeaponEquipped && _equipment.Bag != null)
                {
                    int idx = _equipment.SelectedSlotIndex;
                    if (idx >= 0 && idx < _equipment.Bag.Slots.Count)
                    {
                        var slot = _equipment.Bag.Slots[idx];
                        if (slot != null && slot.Count > 0)
                        {
                            slot.Count--;
                            if (slot.Count <= 0) slot.Item = null;
                        }
                    }
                    _equipment.ReconcileWithInventory(_equipment.Bag);
                    EventBus.Publish(new InventoryChangedEvent(_equipment.Bag.OccupiedSlots, _equipment.Bag.TotalSlots));
                }
                equippedWeapon = null;
                _weaponDurability = 0;
                _trackedWeaponItem = null;
            }

            return true;
        }

        private MeleeHitResult ComputeEquippedHit(bool isHeavy, bool targetBlocking)
        {
            ItemSO item = ResolveWeaponItem();
            if (!ReferenceEquals(_trackedWeaponItem, item))
            {
                _trackedWeaponItem = item;
                _weaponDurability = item is WeaponSO w ? w.MaxDurability : 0;
            }

            if (item is WeaponSO weapon)
            {
                return MeleeCombatLogic.ComputeHit(weapon, isHeavy, targetBlocking, _weaponDurability);
            }
            if (item != null && item.Category == ItemCategory.Weapon)
            {
                float damage = GetCurrentDamage(isHeavy);
                if (targetBlocking)
                {
                    damage *= isHeavy ? MeleeCombatLogic.HeavyBlockPierceMultiplier : MeleeCombatLogic.BlockDamageMultiplier;
                }
                float knockback = 3f * (isHeavy ? 1.45f : 1f);
                return new MeleeHitResult(damage, knockback, _weaponDurability, false, 0f);
            }
            return MeleeCombatLogic.ComputeHit(null, isHeavy, targetBlocking, _weaponDurability);
        }
    }
}
