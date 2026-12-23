using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;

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
        private SurvivalRuntime _survival;
        private InputAction _primaryAction;
        private InputAction _secondaryAction;
        private InputAction _shoveAction;
        private float _cooldownTimer;
        private float _holdTimer;
        private bool _isHoldingPrimary;
        private int _weaponDurability;

        public bool IsBlocking { get; private set; }
        public WeaponSO EquippedWeapon => equippedWeapon;

        private void Awake()
        {
            _fps = GetComponent<FirstPersonController>();
            _valet = GetComponent<ValetDriveController>();
            _cleaner = GetComponent<WindshieldCleaner>();
            _survival = GetComponent<SurvivalRuntime>();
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

            bool blocked = playerCamera == null ||
                           (_fps != null && _fps.IsMovementLocked) ||
                           (_valet != null && _valet.IsDriving) ||
                           (_cleaner != null && _cleaner.IsCleaning);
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

            if (_shoveAction != null && _shoveAction.WasPressedThisFrame())
            {
                TryStrike(isHeavy: false, isShove: true);
            }
        }

        public bool TryStrike(bool isHeavy, bool isShove)
        {
            if (_cooldownTimer > 0f || playerCamera == null) return false;
            float range = equippedWeapon != null ? equippedWeapon.RangeMeters : 2.1f;
            if (isShove) range = 1.9f;

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, range, ~0, QueryTriggerInteraction.Ignore))
            {
                _cooldownTimer = attackCooldown * 0.6f;
                return false;
            }

            var target = hit.collider.GetComponentInParent<Damageable>();
            if (target == null || target.gameObject == gameObject) return false;

            _cooldownTimer = isHeavy ? attackCooldown * 1.4f : attackCooldown;

            if (_survival != null && _survival.Survival != null)
            {
                float stamCost = isHeavy ? 16f : 8f;
                _survival.Survival.Stamina = Mathf.Max(0f, _survival.Survival.Stamina - stamCost);
            }

            MeleeHitResult result = isShove
                ? new MeleeHitResult(2f, 6.5f, _weaponDurability, false, 0.6f)
                : MeleeCombatLogic.ComputeHit(equippedWeapon, isHeavy, target.IsBlocking, _weaponDurability);

            _weaponDurability = result.NextDurability;
            Vector3 pushDir = (target.transform.position - transform.position).normalized;
            float traitMultiplier = StartingTraitApplier.AppliedMeleeMultiplier;
            target.TakeDamage(result.Damage * ProgressionRuntime.GlobalMeleeDamageMultiplier * traitMultiplier, "Player", pushDir, result.Knockback, result.StunSeconds);

            CrimeType crime = target.Role switch
            {
                NpcRole.Police => CrimeType.PoliceAssault,
                NpcRole.Pedestrian => CrimeType.CivilianAssault,
                NpcRole.Shopkeeper => CrimeType.CivilianAssault,
                _ => CrimeType.Assault
            };
            EventBus.Publish(new CrimeCommittedEvent(crime, target.transform.position, "Player", 14f, false));

            if (result.WeaponBroken)
            {
                equippedWeapon = null;
                _weaponDurability = 0;
            }

            return true;
        }
    }
}
