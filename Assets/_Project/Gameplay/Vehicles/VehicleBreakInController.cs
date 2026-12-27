using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Coordina forzar la puerta con ganzua, saquear guantera y radio desde el interior
    /// y salir a la vereda. Nunca enciende ni maneja el auto.
    /// </summary>
    public class VehicleBreakInController : MonoBehaviour
    {
        private enum BreakInPhase
        {
            None,
            Lockpicking,
            Interior
        }

        [SerializeField] private Camera playerCamera;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private SimpleLockpickMinigame lockpickMinigame;
        [SerializeField] private ValetDriveController valetDriveController;
        [SerializeField] private FirstPersonController firstPersonController;
        [SerializeField] private float interactDistance = 3.5f;
        [SerializeField] private float crimeVisibilityRadius = 14f;

        private InputAction _crimeAction;
        private SurvivalRuntime _survival;
        private Cuidacoches.Gameplay.Core.GameBootstrap _bootstrap;
        private PlayerEquipmentState _equipment;
        private InventoryBag _bag;
        private WalletSystem _wallet;
        private CarAIController _activeCar;
        private CarInteriorLootState _loot;
        private BreakInPhase _phase = BreakInPhase.None;
        private bool _showingPrompt;
        private string _lastPromptKey;
        private Transform _savedCameraParent;
        private Vector3 _savedCameraLocalPos;
        private Quaternion _savedCameraLocalRot;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;
        private bool _cameraCaptured;

        private SimpleLockpickMinigame _subscribedLockpick;
        private bool _movementCaptured;
        private int _interiorEnteredFrame = -1;
        private bool _prisonEventSubscribed;
        private Cuidacoches.Gameplay.Parking.WindshieldCleaner _cleaner;
        private Cuidacoches.Gameplay.Parking.ExternalFirstPersonParkController _extPark;
        private Cuidacoches.Gameplay.Parking.ParkingGuideController _guide;

        public bool IsInInterior => _phase == BreakInPhase.Interior;
        public bool IsLockpicking => _phase == BreakInPhase.Lockpicking;
        public CarInteriorLootState CurrentLoot => _loot;
        public CarAIController ActiveCar => _activeCar;
        public SimpleLockpickMinigame Lockpick => lockpickMinigame;

        public void Configure(SimpleLockpickMinigame minigame, ValetDriveController valet = null)
        {
            UnsubscribeLockpick();
            lockpickMinigame = minigame;
            valetDriveController = valet;
        }

        public void BindEquipment(PlayerEquipmentState equipment, InventoryBag bag = null, WalletSystem wallet = null)
        {
            _equipment = equipment;
            if (bag != null) _bag = bag;
            if (wallet != null) _wallet = wallet;
        }

        private void Awake()
        {
            EnsureReferences();
            BindInput();
        }

        private void OnEnable()
        {
            SubscribePrisonEvent();
        }

        private void OnDisable()
        {
            UnsubscribePrisonEvent();
            ResetBreakInState(cancelLockpick: true);
        }

        private void OnDestroy()
        {
            UnsubscribePrisonEvent();
            ResetBreakInState(cancelLockpick: true);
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
            if (_phase != BreakInPhase.None || _activeCar != null)
            {
                ResetBreakInState(cancelLockpick: true);
            }
        }

        private void SubscribeLockpick()
        {
            if (_subscribedLockpick == lockpickMinigame) return;
            UnsubscribeLockpick();
            _subscribedLockpick = lockpickMinigame;
            if (_subscribedLockpick != null)
            {
                _subscribedLockpick.OnCancelled += HandleLockpickCancelled;
            }
        }

        private void UnsubscribeLockpick()
        {
            if (_subscribedLockpick != null)
            {
                _subscribedLockpick.OnCancelled -= HandleLockpickCancelled;
                _subscribedLockpick = null;
            }
        }

        private void ResetBreakInState(bool cancelLockpick)
        {
            UnsubscribeLockpick();
            if (cancelLockpick && lockpickMinigame != null && lockpickMinigame.IsActive)
            {
                lockpickMinigame.CancelLockpick();
            }
            RestoreCameraAndMovement();
            if (_activeCar != null) _activeCar.IsBeingLooted = false;
            _activeCar = null;
            _loot = null;
            _phase = BreakInPhase.None;
            ClearPrompt();
        }

        private void EnsureReferences()
        {
            if (lockpickMinigame == null) lockpickMinigame = GetComponent<SimpleLockpickMinigame>();
            if (lockpickMinigame == null) lockpickMinigame = gameObject.AddComponent<SimpleLockpickMinigame>();
            if (valetDriveController == null) valetDriveController = GetComponent<ValetDriveController>();
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
            if (firstPersonController == null) firstPersonController = FindAnyObjectByType<FirstPersonController>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (_survival == null) _survival = GetComponent<SurvivalRuntime>();
            if (_bootstrap == null) _bootstrap = FindAnyObjectByType<Cuidacoches.Gameplay.Core.GameBootstrap>();
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false);
            _crimeAction = map != null ? map.FindAction("ContextCrime", false) : null;
        }

        public bool CanStartBreakIn(CarAIController car, PlayerEquipmentState equipment)
        {
            if (_phase != BreakInPhase.None) return false;
            if (car == null || equipment == null) return false;
            if (car.State != CarState.Parked) return false;
            if (!equipment.IsLockpickActive) return false;
            if (car.IsBeingLooted || car.IsUnderTheftAttack) return false;
            if (valetDriveController != null && valetDriveController.IsDriving) return false;
            return true;
        }

        public bool TryStartBreakIn(CarAIController car, PlayerEquipmentState equipment, WalletSystem wallet = null, InventoryBag bag = null)
        {
            EnsureReferences();
            if (!CanStartBreakIn(car, equipment)) return false;
            if (lockpickMinigame == null) return false;

            _equipment = equipment;
            if (bag != null) _bag = bag;
            if (wallet != null) _wallet = wallet;
            _activeCar = car;
            _loot = null;
            car.IsBeingLooted = true;
            _phase = BreakInPhase.Lockpicking;
            ClearPrompt();

            if (inputActions != null) lockpickMinigame.Configure(inputActions);
            if (firstPersonController != null) lockpickMinigame.SetFirstPersonController(firstPersonController);
            SubscribeLockpick();
            string neighborhood = car.Zone != null && car.Zone.Config != null ? car.Zone.Config.NeighborhoodId : "urbano";
            lockpickMinigame.SetNeighborhood(neighborhood);
            lockpickMinigame.StartLockpick(car.CarId, HandleLockpickSuccess, HandleLockpickFail);
            return true;
        }

        private void HandleLockpickSuccess()
        {
            UnsubscribeLockpick();
            if (_activeCar == null)
            {
                ResetBreakInState(cancelLockpick: false);
                return;
            }
            string neighborhood = _activeCar.Zone != null && _activeCar.Zone.Config != null
                ? _activeCar.Zone.Config.NeighborhoodId
                : "urbano";
            _loot = CarInteriorLootState.Generate(neighborhood, Random.value, Random.value);
            _loot.CarId = _activeCar.CarId;
            _phase = BreakInPhase.Interior;
            _interiorEnteredFrame = Time.frameCount;
            _activeCar.IsBeingLooted = true;
            bool masked = _equipment != null && _equipment.IsMasked;
            EventBus.Publish(new CrimeCommittedEvent(
                CrimeType.CarTheft,
                _activeCar.transform.position,
                "Player",
                crimeVisibilityRadius,
                masked));
            EnterInteriorCamera();
        }

        private void HandleLockpickFail()
        {
            ConsumeOneLockpick();
            ResetBreakInState(cancelLockpick: false);
        }

        private void HandleLockpickCancelled()
        {
            ResetBreakInState(cancelLockpick: false);
        }

        private void ConsumeOneLockpick()
        {
            if (_bag == null) return;
            int slot = _bag.FindItemSlot("item_lockpick");
            if (slot >= 0) _bag.RemoveAtSlot(slot, 1);
        }

        private void EnterInteriorCamera()
        {
            if (firstPersonController != null && !_movementCaptured)
            {
                _savedMovementLocked = firstPersonController.IsMovementLocked;
                _savedPauseSuppressed = firstPersonController.IsPauseSuppressed;
                _movementCaptured = true;
                firstPersonController.SetMovementLocked(true);
                firstPersonController.SetPauseSuppressed(true);
            }
            if (playerCamera != null && _activeCar != null)
            {
                _savedCameraParent = playerCamera.transform.parent;
                _savedCameraLocalPos = playerCamera.transform.localPosition;
                _savedCameraLocalRot = playerCamera.transform.localRotation;
                _cameraCaptured = true;
                playerCamera.transform.SetParent(_activeCar.transform, false);
                playerCamera.transform.localPosition = new Vector3(0.35f, 1.1f, 0.05f);
                playerCamera.transform.localRotation = Quaternion.identity;
            }
        }

        private void RestoreCameraAndMovement()
        {
            if (playerCamera != null && _cameraCaptured)
            {
                playerCamera.transform.SetParent(_savedCameraParent, false);
                playerCamera.transform.localPosition = _savedCameraLocalPos;
                playerCamera.transform.localRotation = _savedCameraLocalRot;
                _cameraCaptured = false;
            }
            if (firstPersonController != null && _movementCaptured)
            {
                firstPersonController.SetPauseSuppressed(_savedPauseSuppressed);
                firstPersonController.SetMovementLocked(_savedMovementLocked);
                _movementCaptured = false;
            }
        }

        public void ExitInterior()
        {
            ResetBreakInState(cancelLockpick: false);
        }

        public InteriorLootResult TryLootGlovebox()
        {
            if (_loot == null) return default;
            ItemSO item = ResolveCatalogItem(_loot.GloveboxItemId);
            return _loot.TryLootGlovebox(_bag, _wallet, item);
        }

        public InteriorLootResult TryLootRadio()
        {
            if (_loot == null) return default;
            ItemSO item = ResolveCatalogItem(_loot.RadioItemId);
            var result = _loot.TryLootRadio(_bag, item);
            if (result.Success && _activeCar != null)
            {
                bool masked = _equipment != null && _equipment.IsMasked;
                EventBus.Publish(new CrimeCommittedEvent(
                    CrimeType.CarTheft,
                    _activeCar.transform.position,
                    "Player",
                    crimeVisibilityRadius,
                    masked));
            }
            return result;
        }

        private ItemSO ResolveCatalogItem(string itemId)
        {
            if (_bootstrap == null) _bootstrap = FindAnyObjectByType<Cuidacoches.Gameplay.Core.GameBootstrap>();
            return _bootstrap != null ? _bootstrap.ResolveCatalogItem(itemId) : null;
        }

        private void Update()
        {
            if (_activeCar != null && !_activeCar.gameObject.activeInHierarchy)
            {
                ResetBreakInState(cancelLockpick: _phase == BreakInPhase.Lockpicking);
                return;
            }

            if (_phase == BreakInPhase.Lockpicking)
            {
                if (lockpickMinigame == null || !lockpickMinigame.IsActive)
                {
                    ResetBreakInState(cancelLockpick: false);
                }
                return;
            }

            if (_phase == BreakInPhase.Interior)
            {
                TickInterior();
                return;
            }

            TickAimForBreakIn();
        }

        private void TickAimForBreakIn()
        {
            if (firstPersonController != null && firstPersonController.IsMovementLocked)
            {
                ClearPrompt();
                return;
            }
            if (_cleaner == null) _cleaner = FindAnyObjectByType<Cuidacoches.Gameplay.Parking.WindshieldCleaner>();
            if (_cleaner != null && _cleaner.IsCleaning)
            {
                ClearPrompt();
                return;
            }
            if (_extPark == null) _extPark = FindAnyObjectByType<Cuidacoches.Gameplay.Parking.ExternalFirstPersonParkController>();
            if (_extPark != null && _extPark.IsActive)
            {
                ClearPrompt();
                return;
            }
            if (_guide == null) _guide = FindAnyObjectByType<Cuidacoches.Gameplay.Parking.ParkingGuideController>();
            if (_guide != null && _guide.IsBusy)
            {
                ClearPrompt();
                return;
            }

            var equipment = ResolveEquipment();
            if (playerCamera == null || equipment == null || !equipment.IsLockpickActive)
            {
                ClearPrompt();
                return;
            }

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            CarAIController targetCar = null;
            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                var candidate = hit.collider.GetComponentInParent<CarAIController>();
                if (candidate != null && CanStartBreakIn(candidate, equipment)) targetCar = candidate;
            }

            if (targetCar == null)
            {
                ClearPrompt();
                return;
            }

            PublishPrompt("prompt_force_door_lockpick", "F");
            bool actionPressed = _crimeAction != null && _crimeAction.enabled && _crimeAction.WasPressedThisFrame();
            bool fallbackPressed = Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
            if (actionPressed || fallbackPressed)
            {
                var bag = _bag != null ? _bag : (_survival != null ? _survival.Inventory : null);
                var wallet = _wallet != null ? _wallet : (_bootstrap != null ? _bootstrap.Wallet : null);
                TryStartBreakIn(targetCar, equipment, wallet, bag);
            }
        }

        private void TickInterior()
        {
            if (_loot == null || _activeCar == null || !_activeCar.gameObject.activeInHierarchy)
            {
                ExitInterior();
                return;
            }

            var kb = Keyboard.current;
            bool escPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool exitPressed = escPressed
                || (kb != null && Time.frameCount > _interiorEnteredFrame && kb.fKey.wasPressedThisFrame);
            if (exitPressed)
            {
                if (escPressed) firstPersonController?.SuppressPauseForCurrentFrame();
                ExitInterior();
                return;
            }

            if (_loot.CanLootGlovebox)
            {
                PublishPrompt("prompt_loot_glovebox", "E");
                if (kb != null && kb.eKey.wasPressedThisFrame) TryLootGlovebox();
                return;
            }

            if (_loot.CanLootRadio)
            {
                PublishPrompt("prompt_loot_radio", "E");
                if (kb != null && kb.eKey.wasPressedThisFrame) TryLootRadio();
                return;
            }

            PublishPrompt("prompt_exit_car_interior", "Esc / F");
        }

        private PlayerEquipmentState ResolveEquipment()
        {
            if (_equipment != null) return _equipment;
            if (_survival == null) _survival = GetComponent<SurvivalRuntime>();
            if (_survival != null && _survival.Equipment != null) _equipment = _survival.Equipment;
            return _equipment;
        }

        private void PublishPrompt(string key, string hint)
        {
            if (_showingPrompt && _lastPromptKey == key) return;
            _showingPrompt = true;
            _lastPromptKey = key;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", key, hint));
        }

        private void ClearPrompt()
        {
            if (!_showingPrompt) return;
            _showingPrompt = false;
            _lastPromptKey = null;
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }
    }
}
