using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>
    /// Launches rival invasions against neglected player zones (never the home zone), alerts
    /// through the event bus and flips ownership if the defense window expires undefended.
    /// </summary>
    public class TerritoryInvasionScheduler : MonoBehaviour
    {
        private sealed class ActiveInvasion
        {
            public StreetZone Zone;
            public string InvaderId;
            public float RemainingSeconds;
        }

        [SerializeField] private StreetZone[] trackedZones;
        [SerializeField] private float defenseWindowSeconds = 60f;
        [SerializeField] private float vulnerabilityCheckIntervalSeconds = 30f;
        [SerializeField] private float playerPresenceRadiusMeters = 95f;
        [SerializeField] private Transform player;

        private readonly List<ActiveInvasion> _activeInvasions = new List<ActiveInvasion>();
        private readonly Dictionary<string, float> _exposedTime = new Dictionary<string, float>();
        private float _checkTimer;
        private WorkerRosterState _roster;

        public int ActiveInvasionCount => _activeInvasions.Count;
        public float DefenseWindowSeconds => defenseWindowSeconds;
        public WorkerRosterState Roster => _roster;

        public void Configure(StreetZone[] zones, float defenseWindow = 60f, Transform playerTransform = null)
        {
            trackedZones = zones;
            defenseWindowSeconds = Mathf.Max(0.1f, defenseWindow);
            if (playerTransform != null) player = playerTransform;
        }

        public void SetRoster(WorkerRosterState roster)
        {
            _roster = roster;
        }

        public bool IsZoneVulnerable(StreetZone zone, bool playerInBarrio, bool hasWorkingWorker, bool hasToughWorker)
        {
            if (zone == null || zone.OwnerId != "Player") return false;
            if (zone.ZoneId == "cuadra_1") return false;
            if (playerInBarrio) return false;
            if (hasWorkingWorker) return false;
            return true;
        }

        /// <summary>
        /// Evalua vulnerabilidad leyendo el WorkerWorkState/WorkerPersonality real del empleado
        /// asignado: Working o Defending protegen la cuadra; Slacking o Idle la exponen.
        /// </summary>
        public bool IsZoneVulnerable(StreetZone zone, bool playerInBarrio, WorkerRosterState roster)
        {
            if (zone == null || zone.OwnerId != "Player") return false;
            if (zone.ZoneId == "cuadra_1") return false;
            if (playerInBarrio) return false;
            var worker = roster != null ? roster.GetWorkerForZone(zone.ZoneId) : null;
            bool hasWorkingWorker = worker != null && IsProtectingState(worker.WorkState);
            bool hasToughWorker = hasWorkingWorker && worker.Personality == WorkerPersonality.Tough;
            return IsZoneVulnerable(zone, false, hasWorkingWorker, hasToughWorker);
        }

        private static bool IsProtectingState(WorkerWorkState state)
        {
            return state == WorkerWorkState.Working || state == WorkerWorkState.Defending;
        }

        public bool TryStartInvasion(
            StreetZone zone,
            string invaderId = "rival_invader",
            bool hasWorkingWorker = false,
            bool hasToughWorker = false,
            bool playerInBarrio = false)
        {
            if (!IsZoneVulnerable(zone, playerInBarrio, hasWorkingWorker, hasToughWorker)) return false;
            for (int i = 0; i < _activeInvasions.Count; i++)
            {
                if (_activeInvasions[i].Zone == zone) return false;
            }
            if (string.IsNullOrEmpty(invaderId)) invaderId = "rival_invader";
            _activeInvasions.Add(new ActiveInvasion
            {
                Zone = zone,
                InvaderId = invaderId,
                RemainingSeconds = defenseWindowSeconds
            });
            EventBus.Publish(new TerritoryInvasionStartedEvent(zone.ZoneId, invaderId, defenseWindowSeconds));
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            for (int i = _activeInvasions.Count - 1; i >= 0; i--)
            {
                var inv = _activeInvasions[i];
                if (inv.Zone == null)
                {
                    _activeInvasions.RemoveAt(i);
                    continue;
                }
                inv.RemainingSeconds -= deltaTime;
                if (inv.RemainingSeconds <= 0f)
                {
                    LoseZone(inv.Zone, inv.InvaderId);
                    _activeInvasions.RemoveAt(i);
                }
            }
        }

        public void ResolvePlayerDefense(string zoneId, bool playerWon)
        {
            for (int i = _activeInvasions.Count - 1; i >= 0; i--)
            {
                var inv = _activeInvasions[i];
                if (inv.Zone == null || inv.Zone.ZoneId != zoneId) continue;
                if (playerWon)
                {
                    inv.Zone.AddReputation(10f);
                    EventBus.Publish(new TerritoryInvasionResolvedEvent(zoneId, true, "Player"));
                }
                else
                {
                    LoseZone(inv.Zone, inv.InvaderId);
                }
                _activeInvasions.RemoveAt(i);
                return;
            }
        }

        private void LoseZone(StreetZone zone, string invaderId)
        {
            string previous = zone.OwnerId;
            zone.SetOwner(invaderId);
            EventBus.Publish(new StreetZoneOwnerChangedEvent(zone.ZoneId, previous, zone.OwnerId));
            EventBus.Publish(new TerritoryInvasionResolvedEvent(zone.ZoneId, false, zone.OwnerId));
        }

        private void Update()
        {
            Tick(Time.deltaTime);
            if (trackedZones == null || trackedZones.Length == 0) return;
            _checkTimer += Time.deltaTime;
            if (_checkTimer < vulnerabilityCheckIntervalSeconds) return;
            _checkTimer = 0f;
            if (player == null)
            {
                var playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject != null) player = playerObject.transform;
            }
            for (int i = 0; i < trackedZones.Length; i++)
            {
                var zone = trackedZones[i];
                if (zone == null || zone.OwnerId != "Player" || zone.ZoneId == "cuadra_1") continue;
                bool playerInBarrio = player != null &&
                                      Vector3.Distance(player.position, zone.transform.position) <= playerPresenceRadiusMeters;
                bool hasWorkingWorker;
                if (_roster != null)
                {
                    var worker = _roster.GetWorkerForZone(zone.ZoneId);
                    hasWorkingWorker = worker != null && IsProtectingState(worker.WorkState);
                }
                else
                {
                    hasWorkingWorker = zone.AssignedWorkerIds != null && zone.AssignedWorkerIds.Count > 0;
                }
                bool vulnerable = IsZoneVulnerable(zone, playerInBarrio, hasWorkingWorker, false);
                if (!vulnerable)
                {
                    _exposedTime[zone.ZoneId] = 0f;
                    continue;
                }
                float exposed;
                _exposedTime.TryGetValue(zone.ZoneId, out exposed);
                exposed += vulnerabilityCheckIntervalSeconds;
                _exposedTime[zone.ZoneId] = exposed;
                if (exposed >= 60f)
                {
                    TryStartInvasion(zone);
                }
            }
        }
    }
}
