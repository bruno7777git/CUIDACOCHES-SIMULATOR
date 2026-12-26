using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Empire
{
    /// <summary>
    /// Nucleo runtime del imperio de empleados: mantiene roster, simulador remoto, servicio de
    /// supervision y sincroniza la presencia fisica de empleados en barrios activos (<= 95 m).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EmpireRuntime : MonoBehaviour
    {
        [SerializeField] private StreetZone[] zones;
        [SerializeField] private NeighborhoodConfigSO[] neighborhoods;
        [SerializeField] private Transform player;
        [SerializeField] private GameObject hiredWorkerPrefab;
        [SerializeField] private float activeRadiusMeters = 95f;

        private readonly Dictionary<string, HiredWorkerAI> _spawned = new Dictionary<string, HiredWorkerAI>();
        private readonly Dictionary<string, StreetZone> _spawnedZones = new Dictionary<string, StreetZone>();
        private readonly Dictionary<string, StreetZone> _zonesById = new Dictionary<string, StreetZone>();
        private WorkerRosterState _roster = new WorkerRosterState();
        private StreetIncomeSimulator _simulator;
        private WorkerSupervisionService _supervision = new WorkerSupervisionService();
        private HomelessRecruitmentEvaluator _recruitment = new HomelessRecruitmentEvaluator();
        private TimeOfDaySystem _timeOfDay;
        private bool _pausedForTimeSkip;

        public static EmpireRuntime Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
        public WorkerRosterState Roster => _roster;
        public NeighborhoodConfigSO[] Neighborhoods => neighborhoods;
        public StreetIncomeSimulator IncomeSimulator => _simulator;
        public WorkerSupervisionService Supervision => _supervision;
        public HomelessRecruitmentEvaluator Recruitment => _recruitment;
        public IReadOnlyDictionary<string, HiredWorkerAI> SpawnedWorkers => _spawned;
        public float ActiveRadiusMeters => activeRadiusMeters;
        public bool RemoteSimulationPaused { get; set; }
        public bool IsRemoteSimulationPaused => RemoteSimulationPaused || _pausedForTimeSkip;

        /// <summary>Hora absoluta monotona desde el inicio de la partida, usada para cooldowns y supresion.</summary>
        public float CurrentGameTimeHours
        {
            get
            {
                var clock = _timeOfDay != null ? _timeOfDay.Clock : null;
                if (clock == null) return Time.time;
                return (clock.DayNumber - 1) * 21f + (clock.CurrentHour - 7f);
            }
        }

        public void Configure(
            StreetZone[] zoneList = null,
            NeighborhoodConfigSO[] neighborhoodList = null,
            Transform playerTransform = null,
            GameObject workerPrefab = null,
            WorkerRosterState roster = null)
        {
            if (zoneList != null) zones = zoneList;
            if (neighborhoodList != null) neighborhoods = neighborhoodList;
            if (playerTransform != null) player = playerTransform;
            if (workerPrefab != null) hiredWorkerPrefab = workerPrefab;
            if (roster != null) _roster = roster;
            RebuildSimulator();
        }

        private void Awake()
        {
            Instance = this;
            WireSceneReferences();
            RebuildSimulator();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerSleptEvent>(HandleTimeSkip);
            EventBus.Subscribe<PlayerArrestedEvent>(HandleTimeSkip);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerSleptEvent>(HandleTimeSkip);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandleTimeSkip);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            WireSceneReferences();
            var scheduler = FindAnyObjectByType<TerritoryInvasionScheduler>();
            if (scheduler != null) scheduler.SetRoster(_roster);
        }

        private void HandleTimeSkip(PlayerSleptEvent evt)
        {
            _pausedForTimeSkip = true;
        }

        private void HandleTimeSkip(PlayerArrestedEvent evt)
        {
            _pausedForTimeSkip = true;
        }

        private void WireSceneReferences()
        {
            if (zones == null || zones.Length == 0)
            {
                zones = FindObjectsByType<StreetZone>();
            }
            if (player == null)
            {
                var playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject != null) player = playerObject.transform;
            }
            if (_timeOfDay == null) _timeOfDay = FindAnyObjectByType<TimeOfDaySystem>();
        }

        private void RebuildSimulator()
        {
            _zonesById.Clear();
            if (zones != null)
            {
                for (int i = 0; i < zones.Length; i++)
                {
                    if (zones[i] != null && !string.IsNullOrEmpty(zones[i].ZoneId)) _zonesById[zones[i].ZoneId] = zones[i];
                }
            }
            _simulator = new StreetIncomeSimulator(_roster, zones, neighborhoods);
            _simulator.DayProvider = GetCurrentDay;
            _simulator.TimeBlockProvider = GetCurrentTimeBlock;
            _simulator.HourProvider = () => CurrentGameTimeHours;
            _simulator.IsZoneRemote = IsZoneRemote;
        }

        private int GetCurrentDay()
        {
            var clock = _timeOfDay != null ? _timeOfDay.Clock : null;
            if (clock != null) return clock.DayNumber;
            var survival = FindAnyObjectByType<SurvivalRuntime>();
            return survival != null ? survival.CurrentDay : 1;
        }

        private TimeBlock GetCurrentTimeBlock()
        {
            var clock = _timeOfDay != null ? _timeOfDay.Clock : null;
            return clock != null ? clock.CurrentBlock : TimeBlock.Morning;
        }

        public StreetZone FindZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return null;
            if (_zonesById.TryGetValue(zoneId, out var zone)) return zone;
            return null;
        }

        private bool IsZoneRemote(StreetZone zone)
        {
            if (zone == null) return true;
            if (player == null) return true;
            return Vector3.Distance(player.position, zone.transform.position) > activeRadiusMeters;
        }

        private void Update()
        {
            TickRuntime(Time.deltaTime);
        }

        /// <summary>Avanza simulacion remota y presencia fisica; en carcel o salto de tiempo queda pausado.</summary>
        public void TickRuntime(float deltaTime)
        {
            bool skipPaused = _pausedForTimeSkip;
            _pausedForTimeSkip = false;
            bool paused = skipPaused || RemoteSimulationPaused;
            if (_simulator != null) _simulator.TickRemoteSimulation(deltaTime, paused);
            if (!RemoteSimulationPaused) SyncPhysicalWorkers();
        }

        private void SyncPhysicalWorkers()
        {
            var activeIds = new HashSet<string>();
            var workers = _roster.Workers;
            for (int i = 0; i < workers.Count; i++)
            {
                var worker = workers[i];
                if (worker == null || !worker.IsAssigned) continue;
                var zone = FindZone(worker.AssignedZoneId);
                if (zone == null) continue;
                if (IsZoneRemote(zone)) continue;
                activeIds.Add(worker.WorkerId);

                if (_spawned.TryGetValue(worker.WorkerId, out var existing))
                {
                    if (existing == null)
                    {
                        _spawned.Remove(worker.WorkerId);
                        _spawnedZones.Remove(worker.WorkerId);
                    }
                    else if (_spawnedZones.TryGetValue(worker.WorkerId, out var spawnedZone) && spawnedZone != zone)
                    {
                        Destroy(existing.gameObject);
                        _spawned.Remove(worker.WorkerId);
                        _spawnedZones.Remove(worker.WorkerId);
                    }
                    else
                    {
                        continue;
                    }
                }

                var spawned = SpawnWorker(worker, zone);
                if (spawned != null)
                {
                    _spawned[worker.WorkerId] = spawned;
                    _spawnedZones[worker.WorkerId] = zone;
                }
            }

            if (_spawned.Count == 0) return;
            var toRemove = new List<string>();
            foreach (var kv in _spawned)
            {
                if (!activeIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_spawned.TryGetValue(toRemove[i], out var ai) && ai != null) Destroy(ai.gameObject);
                _spawned.Remove(toRemove[i]);
                _spawnedZones.Remove(toRemove[i]);
            }
        }

        private HiredWorkerAI SpawnWorker(WorkerRecord worker, StreetZone zone)
        {
            if (hiredWorkerPrefab == null) return null;
            Vector3 position = zone.CurbMetersToWorld(Mathf.Min(6f, zone.CurbLengthMeters * 0.25f), -1.6f);
            var instance = Instantiate(hiredWorkerPrefab, position, zone.CurbOrigin.rotation, zone.transform);
            instance.name = "HiredWorker_" + worker.WorkerId;
            var ai = instance.GetComponent<HiredWorkerAI>();
            if (ai == null) ai = instance.AddComponent<HiredWorkerAI>();
            ai.Configure(zone, worker);
            return ai;
        }
    }
}
