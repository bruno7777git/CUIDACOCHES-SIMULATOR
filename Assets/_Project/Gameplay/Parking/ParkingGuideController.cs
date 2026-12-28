using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Parking
{
    public class ParkingGuideController : MonoBehaviour
    {
        [SerializeField] private StreetZone streetZone;
        [SerializeField] private TrafficSpawner trafficSpawner;
        [SerializeField] private ParkingGhostPreview ghostPreview;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private FirstPersonController firstPersonController;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float aimMaxDistance = 24f;
        [SerializeField] private LayerMask curbRaycastMask = ~0;
        [SerializeField] private bool vestEquipped;
        [SerializeField] private bool externallyDispatched = true;

        private WalletSystem _wallet;
        private InputActionMap _onFootMap;
        private InputActionMap _guideMap;
        private InputAction _interactAction;
        private InputAction _primaryAction;
        private InputAction _beckonHoldAction;
        private InputAction _stopSignalAction;

        private CarAIController _activeCar;
        private CarAIController _pendingAlignCar;
        private ParkingGuideSession _session;
        private bool _hasValidAimSpot;
        private CurbSpotQueryResult _lastAimSpot;
        private bool _showingGuidePrompt;
        private string _lastGuidePromptKey;
        private string _lastGuidePromptHint;
        private bool _savedJumpSuppressed;
        private bool _pauseSuppressionOwned;
        private bool _controllerFlagsCaptured;
        private int _guideStartedFrame = -1;
        private bool _prisonEventSubscribed;
        private WeatherSystem _weatherSystem;
        private InteractionRaycaster _raycaster;

        public bool IsGuiding => _session != null && _activeCar != null;
        public bool IsBusy => IsGuiding || (_pendingAlignCar != null && _pendingAlignCar.State == CarState.Aligning);
        public CarAIController ActiveCar => _activeCar;

        private void Awake()
        {
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
            _raycaster = GetComponent<InteractionRaycaster>();
            BindInput();
        }

        private void OnEnable()
        {
            SubscribePrisonEvent();
        }

        private void OnDisable()
        {
            UnsubscribePrisonEvent();
            AbortGuiding();
            _guideMap?.Disable();
        }

        private void OnDestroy()
        {
            UnsubscribePrisonEvent();
            AbortGuiding();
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
            if (IsBusy) AbortGuiding();
        }

        public void ConfigureRuntime(
            StreetZone zone,
            WalletSystem wallet,
            TrafficSpawner spawner,
            ParkingGhostPreview preview,
            Camera cam,
            InputActionAsset actions = null,
            FirstPersonController fpsController = null)
        {
            streetZone = zone;
            _wallet = wallet;
            trafficSpawner = spawner;
            ghostPreview = preview;
            playerCamera = cam;
            if (actions != null) inputActions = actions;
            if (fpsController != null) firstPersonController = fpsController;
            BindInput();
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        public bool StartManualGuideForCar(CarAIController car, CurbSpotQueryResult spot)
        {
            if (IsBusy || car == null || !spot.Fits) return false;
            if (!car.AssignParkingSpot(spot)) return false;
            _pendingAlignCar = car;
            car.OnReadyForGuidedReverse += BeginGuiding;
            if (spot.HasObstacleBehind) ghostPreview?.Hide();
            ClearGuidePrompt();
            return true;
        }

        public void BeginGuiding(CarAIController car)
        {
            if (IsGuiding) return;
            StreetZone activeZone = car != null && car.Zone != null ? car.Zone : streetZone;
            if (car == null || car.State != CarState.GuidedReversing || car.Archetype == null || car.Driver == null || activeZone == null) return;

            if (_pendingAlignCar == car)
            {
                _pendingAlignCar.OnReadyForGuidedReverse -= BeginGuiding;
                _pendingAlignCar = null;
            }

            _activeCar = car;
            float halfLen = car.Archetype.LengthMeters * 0.5f;
            float startRearMeters = car.CurbPositionMeters - halfLen;
            float obstacleRearMeters = car.AssignedSpot.RearLimitMeters;

            if (_weatherSystem == null) _weatherSystem = FindAnyObjectByType<WeatherSystem>();
            var timeSystem = FindAnyObjectByType<TimeOfDaySystem>();
            var survival = GetComponent<Cuidacoches.Gameplay.Survival.SurvivalRuntime>();
            bool isNight = timeSystem != null && timeSystem.Clock != null && timeSystem.Clock.CurrentBlock == TimeBlock.Night;
            bool hasFlashlight = survival != null && survival.Equipment != null && survival.Equipment.IsGearEquipped(GearSlot.Flashlight);
            _session = new ParkingGuideSession(
                startPosMeters: startRearMeters,
                obstacleLimitMeters: obstacleRearMeters,
                reverseSpeed: car.Driver.ReverseSpeed,
                brakeDelaySeconds: car.Driver.BrakeDelaySeconds,
                spontaneousPauseEnabled: car.Driver.SpontaneousPauseEnabled,
                pauseIntervalSeconds: car.Driver.PauseIntervalSeconds,
                weatherBrakeMult: _weatherSystem != null ? _weatherSystem.BrakeDistanceMultiplier : 1f,
                isNightWithoutFlashlight: isNight && !hasFlashlight,
                hasPhysicalObstacleBehind: car.AssignedSpot.HasObstacleBehind,
                speedSurgeVariance: car.Driver.SpeedSurgeVariance);

            // Keep ghost preview visible as rear target guide on empty curb; hide when real car is behind
            if (car.AssignedSpot.HasObstacleBehind)
            {
                ghostPreview?.Hide();
            }
            else
            {
                ghostPreview?.Show(activeZone, car.AssignedSpot, car.Archetype.WidthMeters);
            }

            if (firstPersonController != null && !_controllerFlagsCaptured)
            {
                _savedJumpSuppressed = firstPersonController.IsJumpSuppressed;
                // Solo tomamos la supresión de pausa si ya no estaba suprimida por otro panel;
                // si era ajena no la pisamos al terminar la guía.
                _pauseSuppressionOwned = !firstPersonController.IsPauseSuppressed;
                _controllerFlagsCaptured = true;
                firstPersonController.SetJumpSuppressed(true);
                if (_pauseSuppressionOwned) firstPersonController.SetPauseSuppressed(true);
            }
            _guideStartedFrame = Time.frameCount;
            _guideMap?.Enable();
            PublishGuidePrompt("prompt_beckon_hint", "RMB/Esc: Salir");
        }

        public void AbortGuiding()
        {
            if (_session != null)
            {
                _session.Abort();
                _session = null;
            }
            if (_activeCar != null)
            {
                _activeCar.OnReadyForGuidedReverse -= BeginGuiding;
                if (_activeCar.State == CarState.GuidedReversing || _activeCar.State == CarState.Aligning)
                {
                    _activeCar.CancelAndDepart();
                }
                _activeCar = null;
            }
            if (_pendingAlignCar != null)
            {
                _pendingAlignCar.OnReadyForGuidedReverse -= BeginGuiding;
                _pendingAlignCar = null;
            }
            RestoreControllerFlags();
            if (ghostPreview != null) ghostPreview.Hide();
            _guideMap?.Disable();
            ClearGuidePrompt();
        }

        private void RestoreControllerFlags()
        {
            if (firstPersonController != null && _controllerFlagsCaptured)
            {
                firstPersonController.SetJumpSuppressed(_savedJumpSuppressed);
                if (_pauseSuppressionOwned) firstPersonController.SetPauseSuppressed(false);
                _controllerFlagsCaptured = false;
                _pauseSuppressionOwned = false;
            }
        }

        public void TickGuide(float deltaTime)
        {
            if (_session == null) return;

            if (_activeCar == null || !_activeCar.gameObject.activeInHierarchy || _activeCar.State != CarState.GuidedReversing)
            {
                AbortGuiding();
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool inputBlockedByPanel = firstPersonController != null && firstPersonController.IsMovementLocked;
            // Con un panel o pausa abierta se ignora el input crudo (ni cancela ni avanza);
            // más abajo la sesión sigue su tick normal.
            if (!inputBlockedByPanel)
            {
                if (Time.frameCount > _guideStartedFrame)
                {
                    bool escPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
                    bool cancelPressed = escPressed || (mouse != null && mouse.rightButton.wasPressedThisFrame);
                    if (cancelPressed)
                    {
                        if (escPressed) firstPersonController?.SuppressPauseForCurrentFrame();
                        AbortGuiding();
                        return;
                    }
                }

                bool guideMapActive = _guideMap != null && _guideMap.enabled;
                bool hasInputSource = guideMapActive || mouse != null || kb != null;
                if (hasInputSource)
                {
                    bool actionHeld = guideMapActive && _beckonHoldAction != null && _beckonHoldAction.IsPressed();
                    bool fallbackHeld = mouse != null && mouse.leftButton.isPressed;
                    _session.SetBeckonHeld(actionHeld || fallbackHeld);

                    bool actionStop = guideMapActive && _stopSignalAction != null && _stopSignalAction.WasPressedThisFrame();
                    bool fallbackStop = kb != null && kb.spaceKey.wasPressedThisFrame;
                    if (actionStop || fallbackStop)
                    {
                        _session.TriggerStopSignal();
                    }

                    if (_session.State == ParkingGuideState.Reversing)
                    {
                        PublishGuidePrompt("prompt_stop_hint", "RMB/Esc: Salir");
                    }
                    else if (_session.State == ParkingGuideState.WaitingBeckon || _session.State == ParkingGuideState.PausedByDriver)
                    {
                        PublishGuidePrompt("prompt_beckon_hint", "RMB/Esc: Salir");
                    }
                }
            }

            _session.Tick(deltaTime);
            _activeCar.SetGuidedRearPositionMeters(_session.CurrentPositionMeters);

            if (_session.State == ParkingGuideState.Completed)
            {
                FinishGuiding();
            }
        }

        private void Update()
        {
            if (_pendingAlignCar != null && (!_pendingAlignCar.gameObject.activeInHierarchy || _pendingAlignCar.State != CarState.Aligning))
            {
                _pendingAlignCar.OnReadyForGuidedReverse -= BeginGuiding;
                _pendingAlignCar = null;
            }

            if (_session != null)
            {
                TickGuide(Time.deltaTime);
                return;
            }

            if (IsBusy) return;
            if (externallyDispatched) return;

            UpdateSpotAiming();
        }

        private void UpdateSpotAiming()
        {
            if (streetZone == null || trafficSpawner == null || playerCamera == null) return;

            if (_raycaster != null)
            {
                _raycaster.RefreshTargetNow();
                if (_raycaster.CurrentTarget != null)
                {
                    ghostPreview?.Hide();
                    _hasValidAimSpot = false;
                    ResetGuidePromptSilently();
                    return;
                }
            }

            CarAIController waitingCar = trafficSpawner.GetFirstWaitingCar();
            if (waitingCar == null || waitingCar.Archetype == null)
            {
                ghostPreview?.Hide();
                _hasValidAimSpot = false;
                ClearGuidePrompt();
                return;
            }

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, aimMaxDistance, curbRaycastMask)
                && ParkingAimFilter.IsStreetSurface(hit.collider))
            {
                float aimMeters = streetZone.WorldToCurbMeters(hit.point);
                _lastAimSpot = streetZone.CurbSolver.EvaluateSpot(aimMeters, waitingCar.Archetype.LengthMeters);
                _hasValidAimSpot = _lastAimSpot.Fits;
                ghostPreview?.Show(streetZone, _lastAimSpot, waitingCar.Archetype.WidthMeters);

                if (_hasValidAimSpot)
                {
                    PublishGuidePrompt("prompt_call_car", "E");
                    bool callPressed = (_interactAction != null && _interactAction.WasPressedThisFrame()) ||
                                       (_primaryAction != null && _primaryAction.WasPressedThisFrame());
                    if (callPressed && waitingCar.AssignParkingSpot(_lastAimSpot))
                    {
                        _pendingAlignCar = waitingCar;
                        waitingCar.OnReadyForGuidedReverse += BeginGuiding;
                        if (_lastAimSpot.HasObstacleBehind) ghostPreview?.Hide();
                        ClearGuidePrompt();
                    }
                }
                else
                {
                    ClearGuidePrompt();
                }
            }
            else
            {
                ghostPreview?.Hide();
                _hasValidAimSpot = false;
                ClearGuidePrompt();
            }
        }

        private void FinishGuiding()
        {
            var car = _activeCar;
            var session = _session;
            _activeCar = null;
            _session = null;
            RestoreControllerFlags();
            if (ghostPreview != null) ghostPreview.Hide();
            _guideMap?.Disable();
            ClearGuidePrompt();

            StreetZone activeZone = car != null && car.Zone != null ? car.Zone : streetZone;
            if (car == null || car.State != CarState.GuidedReversing || session == null || activeZone == null) return;
            car.OnReadyForGuidedReverse -= BeginGuiding;

            float rawGap = activeZone.CurbSolver.ComputeRearGapMeters(
                car.CarId,
                session.CurrentPositionMeters,
                car.AssignedSpot.RearLimitMeters);
            float gap = car.AssignedSpot.HasObstacleBehind ? rawGap : Mathf.Abs(rawGap);

            bool hasVest = vestEquipped;
            var survival = GetComponent<Cuidacoches.Gameplay.Survival.SurvivalRuntime>();
            if (survival != null && survival.Equipment != null && survival.Equipment.IsGearEquipped(GearSlot.Vest))
            {
                hasVest = true;
            }
            ParkingEvaluationResult rawEval = ParkingEvaluator.Evaluate(
                gapMeters: gap,
                collided: session.Collided,
                isIllegalZone: car.AssignedSpot.IsIllegalZone,
                baseTip: car.Archetype.BaseTipAmount,
                vehicleTipMult: car.Archetype.BaseTipMultiplier,
                driverTipMult: car.Driver.TipMultiplier,
                refusePayChance: car.Driver.RefusePayChance,
                insultChance: car.Driver.InsultChance,
                vestEquipped: hasVest,
                rngRoll01Pay: Random.value,
                rngRoll01Insult: Random.value);
            ParkingEvaluationResult eval = new ParkingEvaluationResult(
                rawEval.Grade,
                rawEval.GapMeters,
                rawEval.IsIllegalZone,
                ProgressionRuntime.ApplyTipModifiers(rawEval.TipAmount),
                rawEval.XpAwarded,
                rawEval.RefusedPayment,
                rawEval.Insulted);

            car.CompleteParking(eval);

            if (eval.TipAmount > 0 && _wallet != null)
            {
                _wallet.AddMoney(eval.TipAmount, TransactionSource.ParkingTip);
            }

            EventBus.Publish(new ParkingCompletedEvent(
                activeZone.ZoneId,
                eval.Grade,
                eval.TipAmount,
                eval.XpAwarded,
                eval.IsIllegalZone,
                eval.RefusedPayment,
                hasVest,
                ProgressionRuntime.GlobalTipMultiplier,
                Cuidacoches.Gameplay.World.CityEventSystem.GlobalTipMultiplier));
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _onFootMap = inputActions.FindActionMap("OnFoot", false) ?? inputActions.FindActionMap("Player", false);
            _guideMap = inputActions.FindActionMap("ParkingGuide", false);
            _interactAction = _onFootMap?.FindAction("Interact", false);
            _primaryAction = _onFootMap?.FindAction("PrimaryAction", false);
            _beckonHoldAction = _guideMap?.FindAction("BeckonHold", false);
            _stopSignalAction = _guideMap?.FindAction("StopSignal", false);
        }

        private void PublishGuidePrompt(string entryKey, string keyHint)
        {
            // Deduplicado: el HUD recibe el prompt solo cuando cambia la clave o el hint.
            if (_showingGuidePrompt && _lastGuidePromptKey == entryKey && _lastGuidePromptHint == keyHint) return;
            _showingGuidePrompt = true;
            _lastGuidePromptKey = entryKey;
            _lastGuidePromptHint = keyHint;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", entryKey, keyHint));
        }

        private void ClearGuidePrompt()
        {
            if (!_showingGuidePrompt) return;
            ResetGuidePromptSilently();
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }

        private void ResetGuidePromptSilently()
        {
            _showingGuidePrompt = false;
            _lastGuidePromptKey = null;
            _lastGuidePromptHint = null;
        }
    }
}
