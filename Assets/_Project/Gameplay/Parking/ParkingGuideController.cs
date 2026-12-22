using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    public class ParkingGuideController : MonoBehaviour
    {
        [SerializeField] private StreetZone streetZone;
        [SerializeField] private TrafficSpawner trafficSpawner;
        [SerializeField] private ParkingGhostPreview ghostPreview;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float aimMaxDistance = 24f;
        [SerializeField] private LayerMask curbRaycastMask = ~0;
        [SerializeField] private bool vestEquipped;

        private WalletSystem _wallet;
        private InputActionMap _onFootMap;
        private InputActionMap _guideMap;
        private InputAction _interactAction;
        private InputAction _primaryAction;
        private InputAction _beckonHoldAction;
        private InputAction _stopSignalAction;

        private CarAIController _activeCar;
        private ParkingGuideSession _session;
        private bool _hasValidAimSpot;
        private CurbSpotQueryResult _lastAimSpot;
        private bool _showingGuidePrompt;

        public bool IsGuiding => _session != null && _activeCar != null;

        private void Awake()
        {
            BindInput();
        }

        private void OnDisable()
        {
            AbortGuiding();
            _guideMap?.Disable();
        }

        public void ConfigureRuntime(
            StreetZone zone,
            WalletSystem wallet,
            TrafficSpawner spawner,
            ParkingGhostPreview preview,
            Camera cam,
            InputActionAsset actions = null)
        {
            streetZone = zone;
            _wallet = wallet;
            trafficSpawner = spawner;
            ghostPreview = preview;
            playerCamera = cam;
            if (actions != null) inputActions = actions;
            BindInput();
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        public void BeginGuiding(CarAIController car)
        {
            if (car == null || car.Archetype == null || car.Driver == null || streetZone == null) return;

            _activeCar = car;
            float halfLen = car.Archetype.LengthMeters * 0.5f;
            float startRearMeters = car.CurbPositionMeters - halfLen;
            float obstacleRearMeters = car.AssignedSpot.RearLimitMeters;

            _session = new ParkingGuideSession(
                startPosMeters: startRearMeters,
                obstacleLimitMeters: obstacleRearMeters,
                reverseSpeed: car.Driver.ReverseSpeed,
                brakeDelaySeconds: car.Driver.BrakeDelaySeconds,
                spontaneousPauseEnabled: car.Driver.SpontaneousPauseEnabled,
                pauseIntervalSeconds: car.Driver.PauseIntervalSeconds);

            ghostPreview?.Hide();
            _guideMap?.Enable();
            PublishGuidePrompt("prompt_beckon_hint", "LMB");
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
                _activeCar = null;
            }
            _guideMap?.Disable();
            ClearGuidePrompt();
        }

        public void TickGuide(float deltaTime)
        {
            if (_session == null) return;

            if (_activeCar == null)
            {
                AbortGuiding();
                return;
            }

            if (_guideMap != null && _guideMap.enabled)
            {
                bool held = _beckonHoldAction != null && _beckonHoldAction.IsPressed();
                _session.SetBeckonHeld(held);

                if (_stopSignalAction != null && _stopSignalAction.WasPressedThisFrame())
                {
                    _session.TriggerStopSignal();
                }

                if (_session.State == ParkingGuideState.Reversing)
                {
                    PublishGuidePrompt("prompt_stop_hint", "Space");
                }
                else if (_session.State == ParkingGuideState.WaitingBeckon || _session.State == ParkingGuideState.PausedByDriver)
                {
                    PublishGuidePrompt("prompt_beckon_hint", "LMB");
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
            if (_session != null)
            {
                TickGuide(Time.deltaTime);
                return;
            }

            UpdateSpotAiming();
        }

        private void UpdateSpotAiming()
        {
            if (streetZone == null || trafficSpawner == null || playerCamera == null) return;

            CarAIController waitingCar = trafficSpawner.GetFirstWaitingCar();
            if (waitingCar == null || waitingCar.Archetype == null)
            {
                ghostPreview?.Hide();
                _hasValidAimSpot = false;
                ClearGuidePrompt();
                return;
            }

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, aimMaxDistance, curbRaycastMask))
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
                        waitingCar.OnReadyForGuidedReverse += BeginGuiding;
                        ghostPreview?.Hide();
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
            _guideMap?.Disable();
            ClearGuidePrompt();

            if (car == null || session == null || streetZone == null) return;
            car.OnReadyForGuidedReverse -= BeginGuiding;

            float gap = streetZone.CurbSolver.ComputeRearGapMeters(
                car.CarId,
                session.CurrentPositionMeters,
                car.AssignedSpot.RearLimitMeters);

            ParkingEvaluationResult eval = ParkingEvaluator.Evaluate(
                gapMeters: gap,
                collided: session.Collided,
                isIllegalZone: car.AssignedSpot.IsIllegalZone,
                baseTip: car.Archetype.BaseTipAmount,
                vehicleTipMult: car.Archetype.BaseTipMultiplier,
                driverTipMult: car.Driver.TipMultiplier,
                refusePayChance: car.Driver.RefusePayChance,
                insultChance: car.Driver.InsultChance,
                vestEquipped: vestEquipped,
                rngRoll01Pay: Random.value,
                rngRoll01Insult: Random.value);

            car.CompleteParking(eval);

            if (eval.TipAmount > 0 && _wallet != null)
            {
                _wallet.AddMoney(eval.TipAmount, TransactionSource.ParkingTip);
            }

            EventBus.Publish(new ParkingCompletedEvent(
                streetZone.ZoneId,
                eval.Grade,
                eval.TipAmount,
                eval.XpAwarded,
                eval.IsIllegalZone));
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
            _showingGuidePrompt = true;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", entryKey, keyHint));
        }

        private void ClearGuidePrompt()
        {
            if (!_showingGuidePrompt) return;
            _showingGuidePrompt = false;
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }
    }
}
