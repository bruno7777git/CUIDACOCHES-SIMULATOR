using System;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Vehicles
{
    public enum CarState
    {
        Approaching,
        WaitingForSpot,
        Aligning,
        GuidedReversing,
        Parked,
        Leaving,
        Despawned
    }

    public class CarAIController : MonoBehaviour
    {
        [SerializeField] private float approachSpeed = 6.0f;
        [SerializeField] private float alignSpeed = 3.5f;
        [SerializeField] private float parkedStaySeconds = 45f;

        private StreetZone _zone;
        private CurbSpotQueryResult _assignedSpot;
        private bool _hasReservation;
        private float _waitTimer;
        private float _stayTimer;
        private Vector3 _alignTargetPos;
        private float _curbPositionMeters;

        public string CarId { get; private set; }
        public CarState State { get; private set; } = CarState.Approaching;
        public VehicleArchetypeSO Archetype { get; private set; }
        public DriverProfileSO Driver { get; private set; }
        public CurbSpotQueryResult AssignedSpot => _assignedSpot;
        public float CurbPositionMeters => _curbPositionMeters;

        public event Action<CarAIController> OnReadyForGuidedReverse;
        public event Action<CarAIController> OnDespawned;

        public void Initialize(StreetZone zone, VehicleArchetypeSO archetype, DriverProfileSO driver)
        {
            _zone = zone;
            Archetype = archetype;
            Driver = driver;
            CarId = $"car_{Guid.NewGuid():N}";
            State = CarState.Approaching;
            _waitTimer = 0f;
            _stayTimer = 0f;
            _hasReservation = false;

            if (_zone != null)
            {
                transform.position = _zone.CurbMetersToWorld(-8f, _zone.LaneOffsetX);
                transform.rotation = _zone.CurbOrigin.rotation;
            }
        }

        public bool AssignParkingSpot(CurbSpotQueryResult spot)
        {
            if (_zone == null || Archetype == null || !spot.Fits) return false;
            if (State != CarState.Approaching && State != CarState.WaitingForSpot) return false;

            if (!_zone.CurbSolver.TryReserveSpot(CarId, spot.StartMeters, spot.EndMeters))
            {
                return false;
            }

            _assignedSpot = spot;
            _hasReservation = true;
            State = CarState.Aligning;

            // Align slightly forward of the target spot so the car reverses into it
            float startReverseFrontOffset = Mathf.Min(_zone.CurbLengthMeters - Archetype.LengthMeters * 0.5f, spot.EndMeters + 1.8f);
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
            if (_zone == null || Archetype == null) return;

            float halfLen = Archetype.LengthMeters * 0.5f;
            float actualStart = _curbPositionMeters - halfLen;
            float actualEnd = _curbPositionMeters + halfLen;
            _zone.CurbSolver.ConfirmParked(CarId, actualStart, actualEnd);
            _hasReservation = true;

            State = CarState.Parked;
            _stayTimer = 0f;

            string barkKey = ResolveBarkKey(result);
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2.1f, "Barks_Strings", barkKey, 3.0f));

            if (result.Grade == ParkingGrade.Crashed)
            {
                EventBus.Publish(new CrimeCommittedEvent(CrimeType.Vandalism, transform.position, "Player", 14f, false));
            }
        }

        public void CancelAndDepart()
        {
            ReleaseReservation();
            State = CarState.Leaving;
        }

        private void Update()
        {
            if (_zone == null) return;

            switch (State)
            {
                case CarState.Approaching:
                {
                    Vector3 waitPos = _zone.CurbMetersToWorld(6f, _zone.LaneOffsetX);
                    transform.position = Vector3.MoveTowards(transform.position, waitPos, approachSpeed * Time.deltaTime);
                    if (Vector3.Distance(transform.position, waitPos) <= 0.15f)
                    {
                        State = CarState.WaitingForSpot;
                        _waitTimer = 0f;
                    }
                    break;
                }
                case CarState.WaitingForSpot:
                {
                    _waitTimer += Time.deltaTime;
                    float patience = Driver != null ? Driver.PatienceSeconds : 18f;
                    if (_waitTimer >= patience)
                    {
                        CancelAndDepart();
                    }
                    break;
                }
                case CarState.Aligning:
                {
                    transform.position = Vector3.MoveTowards(transform.position, _alignTargetPos, alignSpeed * Time.deltaTime);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, _zone.CurbOrigin.rotation, 120f * Time.deltaTime);
                    if (Vector3.Distance(transform.position, _alignTargetPos) <= 0.12f)
                    {
                        State = CarState.GuidedReversing;
                        OnReadyForGuidedReverse?.Invoke(this);
                    }
                    break;
                }
                case CarState.Parked:
                {
                    _stayTimer += Time.deltaTime;
                    if (_stayTimer >= parkedStaySeconds)
                    {
                        CancelAndDepart();
                    }
                    break;
                }
                case CarState.Leaving:
                {
                    Vector3 exitPos = _zone.CurbMetersToWorld(_zone.CurbLengthMeters + 12f, _zone.LaneOffsetX);
                    transform.position = Vector3.MoveTowards(transform.position, exitPos, approachSpeed * Time.deltaTime);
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

        private void OnDestroy()
        {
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

        private static string ResolveBarkKey(ParkingEvaluationResult result)
        {
            if (result.Grade == ParkingGrade.Crashed) return "bark_crash_insult";
            if (result.RefusedPayment) return "bark_stingy_refuse";
            if (result.Grade == ParkingGrade.Millimetric) return "bark_thanks_big";
            if (result.Grade == ParkingGrade.Good) return "bark_thanks_ok";
            return "bark_poor_park";
        }
    }
}
