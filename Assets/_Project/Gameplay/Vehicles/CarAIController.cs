using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Vehicles
{
    public enum CarState
    {
        Approaching,
        WaitingForSpot,
        Aligning,
        AutoParking,
        ValetActive,
        GuidedReversing,
        Parked,
        OwnerReturning,
        WaitingForExitGuide,
        GuidedExiting,
        OfferingPayment,
        Leaving,
        Despawned
    }

    public class CarAIController : MonoBehaviour
    {
        [SerializeField] private float approachSpeed = 6.0f;
        [SerializeField] private float alignSpeed = 3.5f;
        [SerializeField] private float autoParkDurationSeconds = 3.0f;
        [SerializeField] private float parkedStaySeconds = 45f;
        [SerializeField] private float ownerReturnLeadSeconds = 6f;
        [SerializeField] private float exitWaitPatienceSeconds = 15f;
        [SerializeField] private float paymentOfferPatienceSeconds = 11f;
        [SerializeField] private float exitSpeedMetersPerSec = 2.8f;
        [SerializeField] private float exitForwardRunwayMeters = 5.5f;
        [SerializeField] private bool enableValetOffers = false;

        public const float DefaultQueueSpacingMeters = 7.5f;
        public const float MinQueueBumperGapMeters = 2.0f;
        public const float ApproachStopBumperGapMeters = 1.4f;

        private StreetZone _zone;
        private WalletSystem _autoParkWallet;
        private CurbSpotQueryResult _assignedSpot;
        private bool _hasReservation;
        private float _waitTimer;
        private float _stayTimer;
        private float _exitWaitTimer;
        private float _paymentOfferTimer;
        private bool _autonomousExiting;
        private bool _paymentCollected;
        private CarExitSession _exitSession;
        private CarDriverNpcController _driverNpcController;
        private CarExitInteractable _exitInteractable;
        private DriverWindowPaymentInteractable _windowPaymentInteractable;
        private float _autoParkElapsed;
        private float _leavingBlockedTimer;
        private Vector3 _autoParkStartPos;
        private Vector3 _autoParkTargetPos;
        private Vector3 _alignTargetPos;
        private Vector3 _waitTargetPos;
        private float _waitTargetCurbMeters;
        private float _curbPositionMeters;
        private IReadOnlyList<CarAIController> _peerCars;

        private string _carId;
        public string CarId => !string.IsNullOrEmpty(_carId) ? _carId : gameObject.name;
        public CarState State { get; private set; } = CarState.Approaching;
        public VehicleArchetypeSO Archetype { get; private set; }
        public DriverProfileSO Driver { get; private set; }
        public CurbSpotQueryResult AssignedSpot => _assignedSpot;
        public float CurbPositionMeters => _curbPositionMeters;
        public Vector3 WaitTargetPosition => _waitTargetPos;
        public float WaitTargetCurbMeters => _waitTargetCurbMeters;
        public bool IsValetOffered { get; private set; }
        public bool IsScratched { get; private set; }
        public PendingParkingData PendingPayment { get; private set; }
        public CarExitSession ExitSession => _exitSession;
        public bool IsRunningAutonomousExit => _autonomousExiting;
        public int PendingOfferedTipAmount { get; private set; }
        public float ExitWaitRemainingRatio01 => exitWaitPatienceSeconds > 0.01f
            ? Mathf.Clamp01(1f - _exitWaitTimer / exitWaitPatienceSeconds)
            : 0f;
        public float PaymentOfferRemainingRatio01 => paymentOfferPatienceSeconds > 0.01f
            ? Mathf.Clamp01(1f - _paymentOfferTimer / paymentOfferPatienceSeconds)
            : 0f;
        public bool AshtrayLooted { get; set; }
        public bool AtTrafficLight { get; set; }
        public bool IsBeingLooted { get; set; }
        public bool IsUnderTheftAttack { get; set; }
        public bool IsAmbient { get; private set; }
        public bool SuppressAutoDespawn => IsBeingLooted || IsUnderTheftAttack;
        public StreetZone Zone => _zone;

        private void Awake()
        {
            EnsureNavMeshObstacle();
            EnsureExitInteractables();
        }

        private void EnsureExitInteractables()
        {
            if (_exitInteractable == null)
            {
                _exitInteractable = GetComponentInChildren<CarExitInteractable>(true);
                if (_exitInteractable == null)
                {
                    var exitGo = new GameObject("ExitGuideInteractable");
                    exitGo.transform.SetParent(transform, false);
                    _exitInteractable = exitGo.AddComponent<CarExitInteractable>();
                }
            }
            _exitInteractable.Initialize(this);

            if (_windowPaymentInteractable == null)
            {
                _windowPaymentInteractable = GetComponentInChildren<DriverWindowPaymentInteractable>(true);
                if (_windowPaymentInteractable == null)
                {
                    var winGo = new GameObject("DriverWindowPayment");
                    winGo.transform.SetParent(transform, false);
                    _windowPaymentInteractable = winGo.AddComponent<DriverWindowPaymentInteractable>();
                }
            }
            float halfWidth = VehicleHitboxUtility.GetVehicleWidth(this) * 0.5f;
            _windowPaymentInteractable.Initialize(this, halfWidth);
            if (_autoParkWallet != null) _windowPaymentInteractable.SetWallet(_autoParkWallet);
        }

        private void EnsureNavMeshObstacle()
        {
            var obstacle = GetComponent<NavMeshObstacle>();
            if (obstacle == null)
            {
                obstacle = gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                float w = VehicleHitboxUtility.GetVehicleWidth(this) + 0.2f;
                float l = VehicleHitboxUtility.GetVehicleLength(this) + 0.1f;
                obstacle.size = new Vector3(w, 1.6f, l);
                obstacle.center = new Vector3(0f, 0.8f, 0f);
                obstacle.carving = true;
                obstacle.carveOnlyStationary = true;
            }
        }

        public void SetPeerCarsProvider(IReadOnlyList<CarAIController> peerCars)
        {
            _peerCars = peerCars;
        }

        /// <summary>Marks the car as an ambient parked vehicle managed by AmbientParkedCarSpawner.</summary>
        public void MarkAmbientParked()
        {
            IsAmbient = true;
            State = CarState.Parked;
            _stayTimer = 0f;
            EnsureNavMeshObstacle();
        }

        public event Action<CarAIController> OnReadyForGuidedReverse;
        public event Action<CarAIController> OnDespawned;

        public void SetValetOffersEnabled(bool enabled) => enableValetOffers = enabled;

        public void Initialize(StreetZone zone, VehicleArchetypeSO archetype, DriverProfileSO driver, int waitQueueIndex = 0, bool? offerValet = null)
        {
            ReleaseReservation();
            if (_driverNpcController != null) _driverNpcController.CleanupOwnerNpc();
            _zone = zone;
            Archetype = archetype;
            Driver = driver;
            _carId = $"car_{Guid.NewGuid():N}";
            State = CarState.Approaching;
            _waitTimer = 0f;
            _stayTimer = 0f;
            _exitWaitTimer = 0f;
            _paymentOfferTimer = 0f;
            _autonomousExiting = false;
            _paymentCollected = false;
            _exitSession = null;
            PendingOfferedTipAmount = 0;
            _autoParkElapsed = 0f;
            _leavingBlockedTimer = 0f;
            _hasReservation = false;
            IsScratched = false;
            PendingPayment = default;
            AshtrayLooted = false;
            IsBeingLooted = false;
            IsUnderTheftAttack = false;
            IsAmbient = false;
            IsValetOffered = enableValetOffers
                && (offerValet ?? (driver != null && UnityEngine.Random.value < Mathf.Clamp01(driver.ValetOfferChance + CityEventSystem.GlobalValetChanceBonus)));

            VehicleHitboxUtility.EnsureRootBodyCollider(this);
            EnsureExitInteractables();

            if (_zone != null)
            {
                float waitZ = ComputeWaitQueueOffsetMeters(_zone.CurbLengthMeters, waitQueueIndex);
                _waitTargetCurbMeters = waitZ;
                _waitTargetPos = _zone.CurbMetersToWorld(waitZ, _zone.LaneOffsetX);
                float spawnZ = Mathf.Max(-8f, waitZ - 10f);
                transform.position = _zone.CurbMetersToWorld(spawnZ, _zone.LaneOffsetX);
                transform.rotation = _zone.CurbOrigin.rotation;
            }
        }

        public static float ComputeWaitQueueOffsetMeters(float curbLengthMeters, int waitQueueIndex)
        {
            float maxWaitZ = Mathf.Max(3.0f, curbLengthMeters - 4.0f);
            return Mathf.Clamp(14f - Mathf.Max(0, waitQueueIndex) * 6.5f, 3.0f, maxWaitZ);
        }

        /// <summary>
        /// Actualiza el punto de espera de este auto en la cola (por ejemplo cuando el auto de adelante
        /// se estaciona o se va). No reinicia el temporizador de paciencia.
        /// </summary>
        public void SetWaitTargetMeters(float waitMeters)
        {
            if (_zone == null) return;
            _waitTargetCurbMeters = waitMeters;
            _waitTargetPos = _zone.CurbMetersToWorld(waitMeters, _zone.LaneOffsetX);
            if (State == CarState.WaitingForSpot && Vector3.Distance(transform.position, _waitTargetPos) > 0.35f)
            {
                State = CarState.Approaching;
            }
        }

        public void SetInitialSpawnMeters(float spawnMeters)
        {
            if (_zone == null) return;
            transform.position = _zone.CurbMetersToWorld(spawnMeters, _zone.LaneOffsetX);
            transform.rotation = _zone.CurbOrigin.rotation;
        }

        public float GetCurrentCurbMetersUnclamped()
        {
            if (_zone == null) return 0f;
            return _zone.CurbOrigin.InverseTransformPoint(transform.position).z;
        }

        public bool StartAutoPark(CurbSpotQueryResult spot, WalletSystem wallet)
        {
            if (_zone == null || Archetype == null || !spot.Fits) return false;
            if (State != CarState.Approaching && State != CarState.WaitingForSpot) return false;

            if (!_zone.CurbSolver.TryReserveSpot(CarId, spot.StartMeters, spot.EndMeters))
            {
                return false;
            }

            _assignedSpot = spot;
            _hasReservation = true;
            _autoParkWallet = wallet;
            _autoParkElapsed = 0f;
            _autoParkStartPos = transform.position;

            float centerMeters = (spot.StartMeters + spot.EndMeters) * 0.5f;
            _curbPositionMeters = centerMeters;
            _autoParkTargetPos = _zone.CurbMetersToWorld(centerMeters, 0f);
            State = CarState.AutoParking;
            IsValetOffered = false;
            return true;
        }

        public void TickAutoPark(float deltaTime)
        {
            if (State != CarState.AutoParking || _zone == null || Archetype == null) return;

            _autoParkElapsed += Mathf.Max(0f, deltaTime);
            float t = Mathf.Clamp01(_autoParkElapsed / Mathf.Max(0.25f, autoParkDurationSeconds));
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(_autoParkStartPos, _autoParkTargetPos, smooth);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, _zone.CurbOrigin.rotation, 140f * deltaTime);

            if (t >= 1f)
            {
                FinishAutoPark();
            }
        }

        public void EnterValetMode()
        {
            ReleaseReservation();
            IsValetOffered = false;
            State = CarState.ValetActive;
        }

        public void CompleteValetDelivery(ParkingEvaluationResult result, CurbSpotQueryResult? parkedSpot = null, bool caughtStealing = false)
        {
            if (State != CarState.ValetActive) return;
            if (_zone != null && Archetype != null && parkedSpot.HasValue)
            {
                _curbPositionMeters = (parkedSpot.Value.StartMeters + parkedSpot.Value.EndMeters) * 0.5f;
                _zone.CurbSolver.ConfirmParked(CarId, parkedSpot.Value.StartMeters, parkedSpot.Value.EndMeters);
                _hasReservation = true;
            }
            State = CarState.Parked;
            _stayTimer = 0f;
            string barkKey = caughtStealing
                ? "bark_valet_caught_stealing"
                : (result.Grade == ParkingGrade.Crashed ? "bark_crash_insult" : "bark_valet_great");
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", barkKey, 3.0f));
        }

        public bool EnterExternalFirstPersonPark(CurbSpotQueryResult spot)
        {
            if (_zone == null || !spot.Fits) return false;
            if (State != CarState.Approaching && State != CarState.WaitingForSpot) return false;

            if (!_zone.CurbSolver.TryReserveSpot(CarId, spot.StartMeters, spot.EndMeters))
            {
                return false;
            }

            _assignedSpot = spot;
            _hasReservation = true;
            _curbPositionMeters = (spot.StartMeters + spot.EndMeters) * 0.5f;
            IsValetOffered = false;
            State = CarState.ValetActive;
            return true;
        }

        public void EnterExternalFirstPersonPark()
        {
            ReleaseReservation();
            IsValetOffered = false;
            State = CarState.ValetActive;
        }

        public void CompleteExternalFirstPersonPark(ParkingEvaluationResult result, CurbSpotQueryResult? parkedSpot = null)
        {
            if (State != CarState.ValetActive) return;
            if (result.Grade == ParkingGrade.Crashed)
            {
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", ResolveBarkKey(result), 3.0f));
                CancelAndDepart();
                return;
            }
            if (_zone != null && Archetype != null && parkedSpot.HasValue)
            {
                _curbPositionMeters = (parkedSpot.Value.StartMeters + parkedSpot.Value.EndMeters) * 0.5f;
                _zone.CurbSolver.ConfirmParked(CarId, parkedSpot.Value.StartMeters, parkedSpot.Value.EndMeters);
                _hasReservation = true;
            }
            else
            {
                ReleaseReservation();
            }
            SetPendingParkingEvaluation(result);
            State = CarState.Parked;
            _stayTimer = 0f;
            SpawnOwnerIfApplicable();
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", ResolveBarkKey(result), 3.0f));
        }

        private CarDriverNpcController EnsureDriverNpcController()
        {
            if (_driverNpcController == null) _driverNpcController = GetComponent<CarDriverNpcController>();
            if (_driverNpcController == null) _driverNpcController = gameObject.AddComponent<CarDriverNpcController>();
            return _driverNpcController;
        }

        private void SpawnOwnerIfApplicable()
        {
            if (IsAmbient || _zone == null) return;
            EnsureDriverNpcController().SpawnAndWalkAway(this, _zone);
        }

        public void SetPendingParkingEvaluation(ParkingEvaluationResult eval)
        {
            var data = new PendingParkingData(eval)
            {
                IsScratched = IsScratched,
                WasDefendedByPlayer = PendingPayment.WasDefendedByPlayer,
                DefenseBonusAmount = PendingPayment.DefenseBonusAmount,
                OwnerAttacked = PendingPayment.OwnerAttacked,
                TheftSucceeded = PendingPayment.TheftSucceeded
            };
            PendingPayment = data;
        }

        public void MarkDefendedByPlayer(int bonusAmount)
        {
            var data = PendingPayment;
            data.WasDefendedByPlayer = true;
            data.DefenseBonusAmount += Mathf.Max(0, bonusAmount);
            PendingPayment = data;
        }

        public void MarkOwnerAttacked()
        {
            var data = PendingPayment;
            data.OwnerAttacked = true;
            PendingPayment = data;
        }

        public void MarkTheftSucceeded()
        {
            var data = PendingPayment;
            data.TheftSucceeded = true;
            PendingPayment = data;
        }

        public void MarkScratched()
        {
            IsScratched = true;
            var data = PendingPayment;
            data.IsScratched = true;
            PendingPayment = data;
        }

        private void FinishAutoPark()
        {
            float halfLen = Archetype.LengthMeters * 0.5f;
            float actualStart = _curbPositionMeters - halfLen;
            float actualEnd = _curbPositionMeters + halfLen;
            _zone.CurbSolver.ConfirmParked(CarId, actualStart, actualEnd);
            _hasReservation = true;

            float simulatedGap = _assignedSpot.ClearanceMeters < 0.5f ? 0.25f : 0.60f;
            var playerSurvival = FindAnyObjectByType<Cuidacoches.Gameplay.Survival.SurvivalRuntime>();
            bool playerHasVest = playerSurvival != null && playerSurvival.Equipment != null && playerSurvival.Equipment.IsGearEquipped(GearSlot.Vest);
            var rawEval = ParkingEvaluator.Evaluate(
                gapMeters: simulatedGap,
                collided: false,
                isIllegalZone: _assignedSpot.IsIllegalZone,
                baseTip: Archetype.BaseTipAmount,
                vehicleTipMult: Archetype.BaseTipMultiplier,
                driverTipMult: Driver != null ? Driver.TipMultiplier : 1f,
                refusePayChance: 0f,
                insultChance: Driver != null ? Driver.InsultChance : 0.1f,
                vestEquipped: playerHasVest,
                rngRoll01Pay: 1f,
                rngRoll01Insult: UnityEngine.Random.value);
            var eval = new ParkingEvaluationResult(
                rawEval.Grade,
                rawEval.GapMeters,
                rawEval.IsIllegalZone,
                ProgressionRuntime.ApplyTipModifiers(rawEval.TipAmount),
                rawEval.XpAwarded,
                refusedPayment: false,
                rawEval.Insulted);

            SetPendingParkingEvaluation(eval);
            State = CarState.Parked;
            _stayTimer = 0f;
            SpawnOwnerIfApplicable();

            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", ResolveBarkKey(eval), 2.8f));
            EventBus.Publish(new ParkingCompletedEvent(
                _zone.ZoneId,
                eval.Grade,
                0,
                eval.XpAwarded,
                eval.IsIllegalZone,
                refusedPayment: false,
                playerHasVest,
                ProgressionRuntime.GlobalTipMultiplier,
                Cuidacoches.Gameplay.World.CityEventSystem.GlobalTipMultiplier));
        }

        public bool AssignParkingSpot(CurbSpotQueryResult spot)
        {
            if (_zone == null || Archetype == null || !spot.Fits) return false;
            if (State != CarState.Approaching && State != CarState.WaitingForSpot) return false;

            if (!_zone.CurbSolver.TryReserveSpot(CarId, spot.StartMeters, spot.EndMeters))
            {
                return false;
            }

            IsValetOffered = false;

            _assignedSpot = spot;
            _hasReservation = true;
            State = CarState.Aligning;

            // Align 1.8m forward of target spot so even end-of-curb spots have positive reverse runway
            float startReverseFrontOffset = spot.EndMeters + 1.8f;
            _curbPositionMeters = startReverseFrontOffset;
            _alignTargetPos = _zone.CurbMetersToWorld(_curbPositionMeters, 0f);
            return true;
        }

        public void ForceBeginGuidedReverseForTest()
        {
            if (State == CarState.Aligning)
            {
                State = CarState.GuidedReversing;
            }
        }

        public void ForceWaitingForSpotForTest()
        {
            if (_zone != null)
            {
                State = CarState.WaitingForSpot;
                _waitTimer = 0f;
            }
        }

        public void SetGuidedRearPositionMeters(float rearEdgeMeters)
        {
            if (_zone == null || Archetype == null) return;
            float centerMeters = rearEdgeMeters + Archetype.LengthMeters * 0.5f;
            _curbPositionMeters = centerMeters;
            transform.position = _zone.CurbMetersToWorld(centerMeters, 0f);
            transform.rotation = _zone.CurbOrigin.rotation;
        }

        public void CompleteParking(ParkingEvaluationResult result)
        {
            if (State != CarState.GuidedReversing) return;
            if (_zone == null || Archetype == null) return;

            if (result.Grade == ParkingGrade.Crashed)
            {
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", ResolveBarkKey(result), 3.0f));
                EventBus.Publish(new CrimeCommittedEvent(CrimeType.Vandalism, transform.position, "Player", 14f, Cuidacoches.Gameplay.Crime.CrimeMaskUtility.IsPlayerMasked()));
                CancelAndDepart();
                return;
            }

            float halfLen = Archetype.LengthMeters * 0.5f;
            float actualStart = _curbPositionMeters - halfLen;
            float actualEnd = _curbPositionMeters + halfLen;
            _zone.CurbSolver.ConfirmParked(CarId, actualStart, actualEnd);
            _hasReservation = true;

            SetPendingParkingEvaluation(result);
            State = CarState.Parked;
            _stayTimer = 0f;
            SpawnOwnerIfApplicable();

            string barkKey = ResolveBarkKey(result);
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", barkKey, 3.0f));
        }

        public void BeginOwnerReturn()
        {
            if (State != CarState.Parked || IsAmbient || SuppressAutoDespawn) return;
            if (_driverNpcController != null && _driverNpcController.IsOwnerKnockedOut) return;
            _exitWaitTimer = 0f;
            _paymentOfferTimer = 0f;
            _autonomousExiting = false;
            _paymentCollected = false;
            State = CarState.OwnerReturning;
            if (_driverNpcController != null)
            {
                _driverNpcController.BeginReturnToCar();
            }
        }

        public void NotifyOwnerBoarded()
        {
            if (State != CarState.OwnerReturning && State != CarState.Parked) return;
            _exitWaitTimer = 0f;
            _autonomousExiting = false;
            if (_driverNpcController != null)
            {
                _driverNpcController.HideBoardedOwner();
            }
            State = CarState.WaitingForExitGuide;
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", "bark_exit_request", 2.8f));
        }

        private CarExitSession EnsureExitSession()
        {
            if (_exitSession != null) return _exitSession;
            Vector3 targetLanePos = _zone != null
                ? _zone.CurbMetersToWorld(_zone.WorldToCurbMeters(transform.position) + exitForwardRunwayMeters, _zone.LaneOffsetX)
                : transform.position + transform.right * 2.6f + transform.forward * exitForwardRunwayMeters;
            Quaternion targetLaneRot = _zone != null ? _zone.CurbOrigin.rotation : transform.rotation;
            float brakeDelay = Driver != null ? Driver.BrakeDelaySeconds : 0.15f;
            float reversePullOut = ComputeReversePullOutMeters();
            _exitSession = new CarExitSession(transform.position, transform.rotation, targetLanePos, targetLaneRot, exitSpeedMetersPerSec, brakeDelay, reversePullOut);
            return _exitSession;
        }

        private float ComputeReversePullOutMeters()
        {
            float myLen = VehicleHitboxUtility.GetVehicleLength(this);
            float myWidth = VehicleHitboxUtility.GetVehicleWidth(this);
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            float minFrontGap = float.MaxValue;
            if (_peerCars != null)
            {
                for (int i = 0; i < _peerCars.Count; i++)
                {
                    var other = _peerCars[i];
                    if (other == null || other == this || other.State == CarState.Despawned) continue;
                    Vector3 delta = other.transform.position - transform.position;
                    delta.y = 0f;
                    float along = Vector3.Dot(delta, fwd);
                    if (along <= 0f) continue;
                    float lateral = Mathf.Abs(Vector3.Dot(delta, right));
                    float otherWidth = VehicleHitboxUtility.GetVehicleWidth(other);
                    if (lateral >= (myWidth + otherWidth) * 0.5f + 0.15f) continue;
                    float otherLen = VehicleHitboxUtility.GetVehicleLength(other);
                    float gap = along - (myLen + otherLen) * 0.5f;
                    if (gap < minFrontGap) minFrontGap = gap;
                }
            }

            if (minFrontGap < 1.35f)
            {
                return Mathf.Clamp(1.35f - Mathf.Max(0f, minFrontGap), 0.7f, 1.3f);
            }
            return 0f;
        }

        public bool StartGuidedExit()
        {
            if (State != CarState.WaitingForExitGuide || _autonomousExiting) return false;
            EnsureExitSession();
            State = CarState.GuidedExiting;
            return true;
        }

        public void CancelGuidedExit()
        {
            if (State != CarState.GuidedExiting) return;
            if (_exitSession != null && _exitSession.Progress01 >= 0.35f)
            {
                _autonomousExiting = true;
            }
            State = CarState.WaitingForExitGuide;
        }

        public void BeginAutonomousClearAfterOwnerKo()
        {
            MarkOwnerAttacked();
            if (SuppressAutoDespawn || State == CarState.GuidedExiting || State == CarState.Leaving || State == CarState.Despawned)
            {
                return;
            }
            EnsureExitSession();
            _autonomousExiting = true;
            State = CarState.WaitingForExitGuide;
        }

        public void TickGuidedExit(
            float deltaTime,
            bool beckoning,
            Func<Vector3, Quaternion, Vector3, Quaternion, bool> isMoveBlocked)
        {
            if (State != CarState.GuidedExiting) return;
            var session = EnsureExitSession();
            session.Tick(deltaTime, beckoning, isMoveBlocked);
            transform.position = session.CurrentPosition;
            transform.rotation = session.CurrentRotation;

            string zoneId = _zone != null ? _zone.ZoneId : string.Empty;
            if (session.Collided)
            {
                PendingOfferedTipAmount = 0;
                ReleaseReservation();
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", "bark_crash_insult", 3.0f));
                EventBus.Publish(new CarExitCompletedEvent(zoneId, CarId, crashed: true, offeredPayment: false));
                _leavingBlockedTimer = 0f;
                State = CarState.Leaving;
                return;
            }

            if (session.IsCompleted)
            {
                ReleaseReservation();
                float refuseChance = Driver != null ? Driver.RefusePayChance : 0.05f;
                ExitPaymentDecision decision = ExitPaymentEvaluator.Evaluate(
                    PendingPayment,
                    refuseChance,
                    crashedOnExit: false,
                    UnityEngine.Random.value);

                EventBus.Publish(new CarExitCompletedEvent(zoneId, CarId, crashed: false, offeredPayment: decision.WillPay));

                if (decision.WillPay && decision.FinalTipAmount > 0)
                {
                    PendingOfferedTipAmount = decision.FinalTipAmount;
                    _paymentOfferTimer = 0f;
                    _paymentCollected = false;
                    State = CarState.OfferingPayment;
                    _windowPaymentInteractable?.RefreshState();
                    EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", decision.BarkKey, 3.0f));
                }
                else
                {
                    PendingOfferedTipAmount = 0;
                    EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", decision.BarkKey, 3.0f));
                    _leavingBlockedTimer = 0f;
                    State = CarState.Leaving;
                }
            }
        }

        public bool TryCollectWindowPayment(WalletSystem wallet, out int paidAmount)
        {
            paidAmount = 0;
            if (State != CarState.OfferingPayment || _paymentCollected || PendingOfferedTipAmount <= 0)
            {
                return false;
            }

            _paymentCollected = true;
            paidAmount = PendingOfferedTipAmount;
            PendingOfferedTipAmount = 0;

            if (wallet != null)
            {
                wallet.AddMoney(paidAmount, TransactionSource.ParkingTip);
            }

            string zoneId = _zone != null ? _zone.ZoneId : string.Empty;
            bool isIllegal = PendingPayment.HasEvaluation && PendingPayment.BaseEvaluation.IsIllegalZone;
            EventBus.Publish(new ParkingTipCollectedEvent(zoneId, CarId, paidAmount, PendingPayment.WasDefendedByPlayer, isIllegal));
            _leavingBlockedTimer = 0f;
            State = CarState.Leaving;
            return true;
        }

        public void CancelAndDepart()
        {
            ReleaseReservation();
            _autonomousExiting = false;
            PendingOfferedTipAmount = 0;
            _leavingBlockedTimer = 0f;
            State = CarState.Leaving;
        }

        private void Update()
        {
            TickMovement(Time.deltaTime);
        }

        public void TickMovement(float deltaTime)
        {
            if (_zone == null || deltaTime <= 0f) return;

            switch (State)
            {
                case CarState.Approaching:
                {
                    if (HasPeerActivelyManeuvering())
                    {
                        break;
                    }
                    Vector3 toWait = _waitTargetPos - transform.position;
                    toWait.y = 0f;
                    if (toWait.sqrMagnitude <= 0.15f * 0.15f)
                    {
                        State = CarState.WaitingForSpot;
                        break;
                    }

                    Vector3 nextPos = Vector3.MoveTowards(transform.position, _waitTargetPos, approachSpeed * deltaTime);
                    Vector3 moveDir = toWait.normalized;
                    if (!IsBlockedAhead(nextPos, moveDir, ApproachStopBumperGapMeters))
                    {
                        transform.position = nextPos;
                        if (Vector3.Distance(transform.position, _waitTargetPos) <= 0.15f)
                        {
                            State = CarState.WaitingForSpot;
                        }
                    }
                    break;
                }
                case CarState.WaitingForSpot:
                {
                    _waitTimer += deltaTime;
                    float patience = Driver != null ? Driver.PatienceSeconds : 18f;
                    if (_waitTimer >= patience)
                    {
                        CancelAndDepart();
                    }
                    break;
                }
                case CarState.Aligning:
                {
                    transform.position = Vector3.MoveTowards(transform.position, _alignTargetPos, alignSpeed * deltaTime);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, _zone.CurbOrigin.rotation, 120f * deltaTime);
                    if (Vector3.Distance(transform.position, _alignTargetPos) <= 0.12f)
                    {
                        State = CarState.GuidedReversing;
                        OnReadyForGuidedReverse?.Invoke(this);
                    }
                    break;
                }
                case CarState.AutoParking:
                {
                    TickAutoPark(deltaTime);
                    break;
                }
                case CarState.Parked:
                {
                    if (_driverNpcController != null)
                    {
                        _driverNpcController.TickOwner(deltaTime);
                        if (State != CarState.Parked) break;
                    }
                    if (!SuppressAutoDespawn && !IsAmbient)
                    {
                        _stayTimer += deltaTime;
                        float returnThreshold = Mathf.Max(4f, parkedStaySeconds - ownerReturnLeadSeconds);
                        if (_stayTimer >= returnThreshold)
                        {
                            BeginOwnerReturn();
                        }
                    }
                    break;
                }
                case CarState.OwnerReturning:
                {
                    if (_driverNpcController != null)
                    {
                        if (_driverNpcController.IsReturning || _driverNpcController.IsOwnerKnockedOut)
                        {
                            _driverNpcController.TickOwner(deltaTime);
                        }
                        else
                        {
                            NotifyOwnerBoarded();
                        }
                    }
                    else
                    {
                        NotifyOwnerBoarded();
                    }
                    break;
                }
                case CarState.WaitingForExitGuide:
                {
                    if (_autonomousExiting)
                    {
                        var session = EnsureExitSession();
                        session.Tick(deltaTime, beckoning: true, isMoveBlocked: null);
                        transform.position = session.CurrentPosition;
                        transform.rotation = session.CurrentRotation;
                        if (session.IsCompleted)
                        {
                            _autonomousExiting = false;
                            ReleaseReservation();
                            _leavingBlockedTimer = 0f;
                            State = CarState.Leaving;
                        }
                    }
                    else
                    {
                        _exitWaitTimer += deltaTime;
                        if (_exitWaitTimer >= exitWaitPatienceSeconds)
                        {
                            EnsureExitSession();
                            _autonomousExiting = true;
                            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", "bark_exit_impatient", 2.8f));
                        }
                    }
                    break;
                }
                case CarState.OfferingPayment:
                {
                    _paymentOfferTimer += deltaTime;
                    if (_paymentOfferTimer >= paymentOfferPatienceSeconds)
                    {
                        PendingOfferedTipAmount = 0;
                        _leavingBlockedTimer = 0f;
                        State = CarState.Leaving;
                    }
                    break;
                }
                case CarState.Leaving:
                {
                    float lateralOffset = _leavingBlockedTimer >= 2.2f ? _zone.LaneOffsetX + 2.4f : _zone.LaneOffsetX;
                    Vector3 exitPos = _zone.CurbMetersToWorld(_zone.CurbLengthMeters + 12f, lateralOffset);
                    Vector3 toExit = exitPos - transform.position;
                    toExit.y = 0f;
                    Vector3 nextPos = Vector3.MoveTowards(transform.position, exitPos, approachSpeed * deltaTime);

                    bool blocked = _leavingBlockedTimer < 2.2f
                        && toExit.sqrMagnitude > 0.01f
                        && IsBlockedAhead(nextPos, toExit.normalized, ApproachStopBumperGapMeters);

                    if (blocked)
                    {
                        _leavingBlockedTimer += deltaTime;
                    }
                    else
                    {
                        transform.position = nextPos;
                    }

                    if (toExit.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(toExit.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 180f * deltaTime);
                    }

                    if (Vector3.Distance(transform.position, exitPos) <= 0.25f)
                    {
                        State = CarState.Despawned;
                        OnDespawned?.Invoke(this);
                        Destroy(gameObject);
                    }
                    break;
                }
            }
        }

        private bool HasPeerActivelyManeuvering()
        {
            if (_peerCars == null) return false;
            for (int i = 0; i < _peerCars.Count; i++)
            {
                var other = _peerCars[i];
                if (other == null || other == this) continue;
                if (other.State == CarState.ValetActive || other.State == CarState.GuidedExiting)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsBlockedAhead(Vector3 nextPos, Vector3 moveDirFlat, float minBumperGap)
        {
            float myLen = VehicleHitboxUtility.GetVehicleLength(this);
            float myWidth = VehicleHitboxUtility.GetVehicleWidth(this);

            if (_peerCars != null)
            {
                for (int i = 0; i < _peerCars.Count; i++)
                {
                    var other = _peerCars[i];
                    if (other == null || other == this || other.State == CarState.Despawned) continue;

                    float otherLen = VehicleHitboxUtility.GetVehicleLength(other);
                    float otherWidth = VehicleHitboxUtility.GetVehicleWidth(other);
                    if (VehicleHitboxUtility.IsPointAheadBlockedByVehicle(
                        transform.position,
                        moveDirFlat,
                        myLen,
                        myWidth,
                        other.transform.position,
                        otherLen,
                        otherWidth,
                        minBumperGap))
                    {
                        return true;
                    }
                }
            }

            // Protección física adicional contra otros vehículos en escena (tránsito, autos ambientales, etc.)
            return VehicleHitboxUtility.IsMoveBlockedByWorld(
                this,
                transform.position,
                transform.rotation,
                nextPos,
                transform.rotation,
                ~0,
                ignoredExtraRoot: null,
                extraFrontPadding: Mathf.Max(0.25f, minBumperGap * 0.5f));
        }

        private void OnDestroy()
        {
            if (_driverNpcController != null)
            {
                _driverNpcController.CleanupOwnerNpc();
            }
            ReleaseReservation();
        }

        private void ReleaseReservation()
        {
            if (_hasReservation && _zone != null && !string.IsNullOrEmpty(CarId))
            {
                _zone.CurbSolver.ReleaseCar(CarId);
                _hasReservation = false;
            }
        }

        private string ResolveBarkKey(ParkingEvaluationResult result)
        {
            int idx;
            string fallback;
            if (result.Grade == ParkingGrade.Crashed) { idx = 3; fallback = "bark_crash_insult"; }
            else if (result.RefusedPayment) { idx = 4; fallback = "bark_stingy_refuse"; }
            else if (result.Grade == ParkingGrade.Millimetric) { idx = 0; fallback = "bark_thanks_big"; }
            else if (result.Grade == ParkingGrade.Good) { idx = 1; fallback = "bark_thanks_ok"; }
            else { idx = 2; fallback = "bark_poor_park"; }

            if (Driver != null && Driver.BarkKeys != null && idx < Driver.BarkKeys.Length && !string.IsNullOrEmpty(Driver.BarkKeys[idx]))
            {
                return Driver.BarkKeys[idx];
            }
            return fallback;
        }
    }
}
