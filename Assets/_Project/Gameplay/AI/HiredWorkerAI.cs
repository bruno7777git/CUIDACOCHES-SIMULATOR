using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.AI
{
    /// <summary>
    /// Empleado fisico en su cuadra: cuando el barrio esta activo estaciona autos reales en
    /// Working, boludea en Hangout si esta Slacking y defiende robos activos de su zona.
    /// </summary>
    [RequireComponent(typeof(NpcBrain))]
    public class HiredWorkerAI : MonoBehaviour
    {
        [SerializeField] private StreetZone assignedZone;

        private NpcBrain _brain;
        private Damageable _damageable;
        private CarTheftDefenseSystem _theftSystem;
        private float _serviceScanTimer;
        private WorkerWorkState _lastSyncedState = WorkerWorkState.Idle;
        private bool _hasSynced;

        public WorkerRecord Record { get; private set; }
        public bool IsHangout { get; private set; }
        public bool IsWorking { get; private set; }
        public bool IsSkimFightActive { get; private set; }
        public StreetZone AssignedZone => assignedZone != null ? assignedZone : ResolveZone();

        private void OnEnable()
        {
            if (_damageable == null) _damageable = GetComponent<Damageable>();
            if (_damageable != null) _damageable.OnKnockedOut += HandleKnockedOut;
        }

        private void OnDisable()
        {
            if (_damageable != null) _damageable.OnKnockedOut -= HandleKnockedOut;
        }

        /// <summary>El empleado se retoba cuando le reclamás plata afanada y hay que reducirlo.</summary>
        public void BeginSkimFight()
        {
            IsSkimFightActive = true;
            var brain = EnsureBrain();
            if (brain != null) brain.SetState(NpcBrainState.Combat);
        }

        private void HandleKnockedOut(string attackerId)
        {
            if (!IsSkimFightActive || Record == null) return;
            IsSkimFightActive = false;
            var runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindFirstObjectByType<EmpireRuntime>();
            WalletSystem wallet = null;
            var bootstrap = FindFirstObjectByType<Cuidacoches.Gameplay.Core.GameBootstrap>();
            if (bootstrap != null) wallet = bootstrap.Wallet;
            if (runtime != null) runtime.Supervision.RecoverSkimmedAfterFight(Record, wallet);
            else new WorkerSupervisionService().RecoverSkimmedAfterFight(Record, wallet);
            var brain = EnsureBrain();
            if (brain != null) brain.SetState(NpcBrainState.KnockedOut);
        }

        public void Configure(StreetZone zone, WorkerRecord record = null)
        {
            assignedZone = zone;
            if (record != null) SyncFromRecord(record);
        }

        public void SyncFromRecord(WorkerRecord record)
        {
            Record = record;
            _hasSynced = true;
            if (record == null)
            {
                IsHangout = false;
                IsWorking = false;
                return;
            }
            _lastSyncedState = record.WorkState;
            var brain = EnsureBrain();
            switch (record.WorkState)
            {
                case WorkerWorkState.Slacking:
                    IsHangout = true;
                    IsWorking = false;
                    if (brain != null) brain.SetState(NpcBrainState.Hangout);
                    break;
                case WorkerWorkState.Working:
                case WorkerWorkState.Defending:
                    IsHangout = false;
                    IsWorking = true;
                    if (brain != null) brain.SetState(NpcBrainState.WorkStreet);
                    break;
                default:
                    IsHangout = false;
                    IsWorking = false;
                    if (brain != null) brain.SetState(NpcBrainState.Idle);
                    break;
            }
        }

        public bool TryServiceWaitingCar(CarAIController car)
        {
            if (Record == null || IsHangout) return false;
            if (Record.WorkState != WorkerWorkState.Working && Record.WorkState != WorkerWorkState.Defending) return false;
            if (car == null || car.Archetype == null) return false;
            if (car.State != CarState.Approaching && car.State != CarState.WaitingForSpot) return false;

            var zone = AssignedZone;
            if (zone == null) return false;
            if (car.Zone != null && car.Zone != zone) return false;

            float length = car.Archetype.LengthMeters;
            float half = length * 0.5f;
            CurbSpotQueryResult spot = default;
            bool found = false;
            for (float center = half + 0.25f; center <= zone.CurbLengthMeters - half; center += 1.5f)
            {
                var candidate = zone.CurbSolver.EvaluateSpot(center, length);
                if (candidate.Fits && !candidate.IsIllegalZone)
                {
                    spot = candidate;
                    found = true;
                    break;
                }
            }
            if (!found) return false;
            if (!car.StartAutoPark(spot, null)) return false;

            int grossTip = Mathf.Max(1, car.Archetype.BaseTipAmount);
            float skimFraction = Record.Personality == WorkerPersonality.Skimmer
                ? StreetIncomeSimulator.GetSkimFraction(Record.WorkerId)
                : 0f;
            Record.RecordIncome(grossTip, skimFraction);
            var brain = EnsureBrain();
            if (brain != null) brain.SetState(NpcBrainState.WorkStreet);
            IsWorking = true;
            return true;
        }

        private NpcBrain EnsureBrain()
        {
            if (_brain == null) _brain = GetComponent<NpcBrain>();
            return _brain;
        }

        private StreetZone ResolveZone()
        {
            if (Record == null || string.IsNullOrEmpty(Record.AssignedZoneId)) return null;
            var zones = FindObjectsByType<StreetZone>(FindObjectsSortMode.None);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null && zones[i].ZoneId == Record.AssignedZoneId)
                {
                    assignedZone = zones[i];
                    return assignedZone;
                }
            }
            return null;
        }

        private void Update()
        {
            if (Record == null) return;
            if (_damageable == null) _damageable = GetComponent<Damageable>();
            if (_damageable != null && _damageable.State.IsKnockedOut) return;
            if (!_hasSynced || Record.WorkState != _lastSyncedState) SyncFromRecord(Record);
            if (IsHangout) return;

            var zone = AssignedZone;
            if (zone == null) return;

            if (_theftSystem == null) _theftSystem = FindFirstObjectByType<CarTheftDefenseSystem>();
            if (_theftSystem != null) _theftSystem.InterruptEarliestByWorkerInZone(zone.ZoneId);

            _serviceScanTimer -= Time.deltaTime;
            if (_serviceScanTimer > 0f) return;
            _serviceScanTimer = 0.5f;
            var cars = FindObjectsByType<CarAIController>(FindObjectsSortMode.None);
            for (int i = 0; i < cars.Length; i++)
            {
                var car = cars[i];
                if (car == null || car.Zone != zone) continue;
                if (car.State != CarState.WaitingForSpot && car.State != CarState.Approaching) continue;
                float distance = Vector3.Distance(transform.position, car.transform.position);
                if (distance > 1.6f)
                {
                    var brain = EnsureBrain();
                    if (brain != null) brain.MoveTowards(car.transform.position, 0.8f);
                    break;
                }
                if (TryServiceWaitingCar(car)) break;
            }
        }
    }
}
