using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Vehicles
{
    public class ValetDriveController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private ParkingDispatchController dispatchController;
        [SerializeField] private InputActionAsset inputActions;

        [Header("Arcade Driving")]
        [SerializeField] private float maxForwardSpeed = 13f;
        [SerializeField] private float maxReverseSpeed = 6.5f;
        [SerializeField] private float acceleration = 16f;
        [SerializeField] private float steerSpeedDegrees = 88f;
        [SerializeField] private float handbrakeDecel = 22f;
        [SerializeField] private float maxValetRadiusMeters = 45f;

        private WalletSystem _wallet;
        private InputActionMap _drivingMap;
        private InputAction _throttleAction;
        private InputAction _steerAction;
        private InputAction _handbrakeAction;
        private InputAction _stealAshtrayAction;
        private InputAction _exitAction;
        private InputAction _lookAction;

        private CarAIController _activeCar;
        private ValetSession _session;
        private float _currentSpeed;
        private float _damageRatio;
        private float _cabinYaw;
        private CharacterController _playerCC;
        private InteractionRaycaster _playerRaycaster;
        private CarKeyingController _playerKeying;
        private Transform _savedCameraParent;
        private Vector3 _savedCameraLocalPos;
        private Quaternion _savedCameraLocalRot;
        private bool _cameraCaptured;
        private bool _playerStateCaptured;
        private bool _savedPlayerEnabled;
        private bool _savedPlayerCCEnabled;
        private bool _savedRaycasterEnabled;
        private bool _savedKeyingEnabled;
        private bool _savedMovementLocked;

        public bool IsDriving => _activeCar != null && _session != null;

        private void Awake()
        {
            BindInput();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PrisonEnteredEvent>(HandlePrisonEntered);
            if (dispatchController != null)
            {
                dispatchController.OnValetAccepted += BeginValet;
            }
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PrisonEnteredEvent>(HandlePrisonEntered);
            if (dispatchController != null)
            {
                dispatchController.OnValetAccepted -= BeginValet;
            }
            if (IsDriving)
            {
                ExitValet(deliver: false);
            }
        }

        private void HandlePrisonEntered(PrisonEnteredEvent evt)
        {
            if (IsDriving)
            {
                ExitValet(deliver: false);
            }
        }

        public void ConfigureRuntime(
            FirstPersonController fps,
            Camera cam,
            ParkingDispatchController dispatch,
            InputActionAsset actions,
            WalletSystem wallet)
        {
            if (dispatchController != null) dispatchController.OnValetAccepted -= BeginValet;

            playerController = fps;
            playerCamera = cam;
            dispatchController = dispatch;
            inputActions = actions;
            _wallet = wallet;
            BindInput();

            if (isActiveAndEnabled && dispatchController != null)
            {
                dispatchController.OnValetAccepted += BeginValet;
            }
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        public void BeginValet(CarAIController car)
        {
            if (IsDriving || car == null || car.Archetype == null) return;

            _activeCar = car;
            _currentSpeed = 0f;
            _damageRatio = 0f;
            _cabinYaw = 0f;

            int baseTip = Mathf.RoundToInt(car.Archetype.BaseTipAmount * car.Archetype.BaseTipMultiplier * 1.9f);
            bool hasLoot = car.Archetype.HasAshtrayLoot && !car.AshtrayLooted;
            _session = new ValetSession(car.transform.position, maxValetRadiusMeters, baseTip, hasLoot, Random.Range(10, 28));

            if (playerController != null)
            {
                _playerCC = playerController.GetComponent<CharacterController>();
                _playerRaycaster = playerController.GetComponent<InteractionRaycaster>();
                _playerKeying = playerController.GetComponent<CarKeyingController>();
                // Guardamos el estado previo para no desbloquear a ciegas si había otro bloqueo activo.
                _savedPlayerEnabled = playerController.enabled;
                _savedMovementLocked = playerController.IsMovementLocked;
                _savedPlayerCCEnabled = _playerCC != null && _playerCC.enabled;
                _savedRaycasterEnabled = _playerRaycaster != null && _playerRaycaster.enabled;
                _savedKeyingEnabled = _playerKeying != null && _playerKeying.enabled;
                _playerStateCaptured = true;
                playerController.SetMovementLocked(true);
                playerController.enabled = false;
                if (_playerCC != null) _playerCC.enabled = false;
                if (_playerRaycaster != null) _playerRaycaster.enabled = false;
                if (_playerKeying != null) _playerKeying.enabled = false;
            }

            if (playerCamera != null)
            {
                _savedCameraParent = playerCamera.transform.parent;
                _savedCameraLocalPos = playerCamera.transform.localPosition;
                _savedCameraLocalRot = playerCamera.transform.localRotation;
                _cameraCaptured = true;

                playerCamera.transform.SetParent(car.transform, false);
                playerCamera.transform.localPosition = new Vector3(-0.38f, 1.18f, 0.12f);
                playerCamera.transform.localRotation = Quaternion.identity;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            dispatchController?.SetValetDrivingActive(true);
            _drivingMap?.Enable();

            EventBus.Publish(new ValetStartedEvent(car.CarId, baseTip));
            EventBus.Publish(new DriverBarkEvent(car.transform.position + Vector3.up * 2.1f, "Barks_Strings", "bark_valet_offer", 2.4f));
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "prompt_valet_controls", string.Empty));
        }

        private void Update()
        {
            if (!IsDriving) return;
            if (_activeCar == null)
            {
                ExitValet(deliver: false);
                return;
            }

            float throttle = _throttleAction != null ? _throttleAction.ReadValue<float>() : 0f;
            float steer = _steerAction != null ? _steerAction.ReadValue<float>() : 0f;
            bool handbrake = _handbrakeAction != null && _handbrakeAction.IsPressed();

            if (handbrake)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, handbrakeDecel * Time.deltaTime);
            }
            else if (Mathf.Abs(throttle) > 0.01f)
            {
                float targetSpeed = throttle > 0f ? throttle * maxForwardSpeed : throttle * maxReverseSpeed;
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, acceleration * Time.deltaTime);
            }
            else
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, 8f * Time.deltaTime);
            }

            Vector3 prevPos = _activeCar.transform.position;
            Quaternion prevRot = _activeCar.transform.rotation;
            Quaternion nextRot = prevRot;

            // Arcade steering proportional to movement speed (supports drifting with handbrake)
            if (Mathf.Abs(_currentSpeed) > 0.15f)
            {
                float dirSign = _currentSpeed >= 0f ? 1f : -1f;
                float speedFactor = Mathf.Clamp01(Mathf.Abs(_currentSpeed) / 3.5f);
                float driftBoost = handbrake ? 1.55f : 1.0f;
                float deltaYaw = steer * steerSpeedDegrees * driftBoost * speedFactor * dirSign * Time.deltaTime;
                nextRot = prevRot * Quaternion.Euler(0f, deltaYaw, 0f);
            }

            Vector3 deltaMove = (nextRot * Vector3.forward) * (_currentSpeed * Time.deltaTime);
            Vector3 nextPos = prevPos + deltaMove;

            Transform playerRoot = playerController != null ? playerController.transform : null;
            bool blocked = (deltaMove.sqrMagnitude > 0.00001f || Quaternion.Angle(prevRot, nextRot) > 0.05f)
                && VehicleHitboxUtility.IsMoveBlockedByWorld(
                    _activeCar,
                    prevPos,
                    prevRot,
                    nextPos,
                    nextRot,
                    ~0,
                    ignoredExtraRoot: playerRoot,
                    extraFrontPadding: 0.05f);

            if (blocked)
            {
                if (Mathf.Abs(_currentSpeed) > 2.2f)
                {
                    _damageRatio = Mathf.Clamp01(_damageRatio + 0.25f);
                }
                _currentSpeed = -_currentSpeed * 0.25f;
            }
            else
            {
                _activeCar.transform.position = nextPos;
                _activeCar.transform.rotation = nextRot;
            }

            // Subtle cabin head look
            if (_lookAction != null && playerCamera != null)
            {
                Vector2 look = _lookAction.ReadValue<Vector2>() * 0.08f;
                _cabinYaw = Mathf.Clamp(_cabinYaw + look.x, -55f, 55f);
                playerCamera.transform.localRotation = Quaternion.Euler(4f, _cabinYaw, 0f);
            }

            // Distance-based CarTheft check
            if (_session.EvaluateDistanceAndTriggerTheft(_activeCar.transform.position))
            {
                Vector3 theftPos = _activeCar.transform.position;
                EventBus.Publish(new CrimeCommittedEvent(CrimeType.CarTheft, theftPos, "Player", 22f, Cuidacoches.Gameplay.Crime.CrimeMaskUtility.IsPlayerMasked()));
                EventBus.Publish(new DriverBarkEvent(theftPos + Vector3.up * 2.1f, "Barks_Strings", "bark_car_stolen", 3.5f));
                ExitValet(deliver: false, clearPrompt: false);
                EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "valet_theft_alert", string.Empty));
                return;
            }

            // Loot ashtray
            if (_stealAshtrayAction != null && _stealAshtrayAction.WasPressedThisFrame())
            {
                bool ownerWatching = Vector3.Distance(_activeCar.transform.position, _activeCar.Zone != null ? _activeCar.Zone.CurbOrigin.position : _activeCar.transform.position) < 9f && Random.value < 0.35f;
                if (_session.TryLootAshtray(ownerWatching, out int stolenCash, out bool caught))
                {
                    _activeCar.AshtrayLooted = true;
                    if (stolenCash > 0 && _wallet != null)
                    {
                        _wallet.AddMoney(stolenCash, TransactionSource.CombatLoot);
                    }
                    if (caught)
                    {
                        EventBus.Publish(new CrimeCommittedEvent(CrimeType.CarTheft, _activeCar.transform.position, "Player", 14f, Cuidacoches.Gameplay.Crime.CrimeMaskUtility.IsPlayerMasked()));
                        EventBus.Publish(new DriverBarkEvent(_activeCar.transform.position + Vector3.up * 2.1f, "Barks_Strings", "bark_valet_caught_stealing", 3.0f));
                    }
                }
            }

            if (_exitAction != null && _exitAction.WasPressedThisFrame())
            {
                ExitValet(deliver: true);
            }
        }

        private void ExitValet(bool deliver, bool clearPrompt = true)
        {
            var car = _activeCar;
            var session = _session;
            _activeCar = null;
            _session = null;

            _drivingMap?.Disable();
            dispatchController?.SetValetDrivingActive(false);
            if (clearPrompt)
            {
                EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            }

            // Restore camera and player right beside the driver door
            if (playerCamera != null && _cameraCaptured)
            {
                _cameraCaptured = false;
                playerCamera.transform.SetParent(_savedCameraParent, false);
                playerCamera.transform.localPosition = _savedCameraLocalPos;
                playerCamera.transform.localRotation = _savedCameraLocalRot;
            }

            if (playerController != null)
            {
                if (car != null)
                {
                    playerController.transform.position = car.transform.position - car.transform.right * (car.Archetype != null ? car.Archetype.WidthMeters * 0.85f + 0.6f : 1.8f) + Vector3.up * 0.1f;
                }
                if (_playerStateCaptured)
                {
                    if (_playerCC != null) _playerCC.enabled = _savedPlayerCCEnabled;
                    playerController.enabled = _savedPlayerEnabled;
                    if (_playerRaycaster != null) _playerRaycaster.enabled = _savedRaycasterEnabled;
                    if (_playerKeying != null) _playerKeying.enabled = _savedKeyingEnabled;
                    playerController.SetMovementLocked(_savedMovementLocked);
                    _playerStateCaptured = false;
                }
                else
                {
                    if (_playerCC != null) _playerCC.enabled = true;
                    playerController.enabled = true;
                    if (_playerRaycaster != null) _playerRaycaster.enabled = true;
                    if (_playerKeying != null) _playerKeying.enabled = true;
                    playerController.SetMovementLocked(false);
                }
            }

            if (deliver && car != null && session != null && car.Zone != null && car.Archetype != null)
            {
                Vector3 localPos = car.Zone.CurbOrigin.InverseTransformPoint(car.transform.position);
                bool nearCurb = Mathf.Abs(localPos.x) <= 2.4f && localPos.z >= -1f && localPos.z <= car.Zone.CurbLengthMeters + 1f;
                float curbPos = car.Zone.WorldToCurbMeters(car.transform.position);
                var query = nearCurb
                    ? car.Zone.CurbSolver.EvaluateSpot(curbPos, car.Archetype.LengthMeters)
                    : new CurbSpotQueryResult(false, false, 0f, 0f, 0f, CurbZoneType.LegalCurb, 0f);

                ParkingGrade grade = _damageRatio >= 0.75f
                    ? ParkingGrade.Crashed
                    : (!nearCurb || !query.Fits
                        ? ParkingGrade.Poor
                        : (query.ClearanceMeters < 0.75f ? ParkingGrade.Millimetric : ParkingGrade.Good));

                int tip = ProgressionRuntime.ApplyTipModifiers(session.ComputeDeliveryTip(grade, _damageRatio));
                int xp = grade == ParkingGrade.Millimetric ? 40 : (grade == ParkingGrade.Good ? 25 : 5);

                var eval = new ParkingEvaluationResult(grade, 0.25f, query.IsIllegalZone, tip, xp, tip == 0, session.CaughtStealing || grade == ParkingGrade.Crashed);
                car.CompleteValetDelivery(eval, query.Fits ? query : (CurbSpotQueryResult?)null, session.CaughtStealing);

                if (tip > 0 && _wallet != null)
                {
                    _wallet.AddMoney(tip, TransactionSource.ValetTip);
                }
                // Publish only ValetCompletedEvent so valet_complete_toast is not overwritten on the same frame
                EventBus.Publish(new ValetCompletedEvent(car.CarId, grade, tip, xp, session.CaughtStealing));
            }
            else if (car != null)
            {
                car.CancelAndDepart();
            }
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _drivingMap = inputActions.FindActionMap("Driving", false);
            _throttleAction = _drivingMap?.FindAction("ThrottleBrake", false);
            _steerAction = _drivingMap?.FindAction("Steer", false);
            _handbrakeAction = _drivingMap?.FindAction("Handbrake", false);
            _stealAshtrayAction = _drivingMap?.FindAction("StealAshtray", false);
            _exitAction = _drivingMap?.FindAction("ExitVehicle", false);
            _lookAction = _drivingMap?.FindAction("Look", false);
        }
    }
}
