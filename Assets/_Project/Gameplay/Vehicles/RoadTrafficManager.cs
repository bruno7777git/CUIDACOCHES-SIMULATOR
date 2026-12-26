using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Administra la población de autos circulando en vivo por el grafo RoadWaypointNode
    /// (cruz de avenidas, rotonda central y anillo perimetral).
    /// </summary>
    public class RoadTrafficManager : MonoBehaviour
    {
        [SerializeField] private GameObject[] carPrefabs;
        [SerializeField] private List<RoadWaypointNode> spawnNodes = new List<RoadWaypointNode>();
        [SerializeField] private int targetTrafficCars = 14;
        [SerializeField] private int maxTotalTrafficCars = 30;
        [SerializeField] private float minSpawnSpacing = 14f;
        [SerializeField] private float bonusSpawnIntervalSeconds = 1.5f;

        private readonly List<RoadTrafficAgent> _agents = new List<RoadTrafficAgent>();
        private readonly List<RoadTrafficAgent> _eventBonusAgents = new List<RoadTrafficAgent>();
        private readonly Dictionary<string, List<RoadTrafficAgent>> _bonusAgentsByEvent = new Dictionary<string, List<RoadTrafficAgent>>();
        private readonly Dictionary<string, int> _pendingBonusSpawns = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _bonusQuotaByEvent = new Dictionary<string, int>();
        private readonly List<RoadWaypointNode> _candidateBuffer = new List<RoadWaypointNode>();
        private readonly List<string> _tempEventKeys = new List<string>();
        private int _bonusTargetDelta;
        private float _bonusSpawnTimer;
        private bool _subscribed;

        public int ActiveCount
        {
            get
            {
                PruneDestroyed();
                return _agents.Count;
            }
        }

        public int BonusAgentCount
        {
            get
            {
                PruneDestroyed();
                return _eventBonusAgents.Count;
            }
        }

        public int MaxTotalTrafficCars
        {
            get => maxTotalTrafficCars;
            set => maxTotalTrafficCars = Mathf.Max(1, value);
        }

        public int EffectiveTargetTrafficCars => Mathf.Min(maxTotalTrafficCars, targetTrafficCars + _bonusTargetDelta);

        public int PendingBonusSpawns
        {
            get
            {
                int total = 0;
                foreach (var kvp in _pendingBonusSpawns) total += kvp.Value;
                return total;
            }
        }

        public static int GetBonusCarsForEvent(string eventId)
        {
            switch (eventId)
            {
                case "event_match_day": return 8;
                case "event_concert": return 7;
                case "event_nightclub": return 6;
                default: return 0;
            }
        }

        public int GetBonusCountForEvent(string eventId)
        {
            PruneDestroyed();
            if (string.IsNullOrEmpty(eventId)) return 0;
            return _bonusAgentsByEvent.TryGetValue(eventId, out var list) ? list.Count : 0;
        }

        public void Configure(GameObject[] prefabs, List<RoadWaypointNode> nodes, int count = 14)
        {
            carPrefabs = prefabs;
            spawnNodes = nodes ?? new List<RoadWaypointNode>();
            targetTrafficCars = Mathf.Max(1, count);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            ClearAllBonusTraffic();
        }

        private void Start()
        {
            SpawnInitialTraffic();
            SyncWithActiveEvents();
        }

        private void Update()
        {
            if (_pendingBonusSpawns.Count == 0) return;
            _bonusSpawnTimer += Time.deltaTime;
            if (_bonusSpawnTimer >= bonusSpawnIntervalSeconds)
            {
                _bonusSpawnTimer = 0f;
                ProcessPendingBonusSpawns(1);
            }
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Subscribe<CityEventEndedEvent>(HandleCityEventEnded);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Unsubscribe<CityEventEndedEvent>(HandleCityEventEnded);
        }

        public void SyncWithActiveEvents()
        {
            var eventSystem = CityEventSystem.Instance;
            if (eventSystem == null) return;
            var activeCrowdEvents = eventSystem.GetActiveCrowdEvents();
            for (int i = 0; i < activeCrowdEvents.Count; i++)
            {
                if (activeCrowdEvents[i] != null)
                {
                    QueueEventTrafficSurge(activeCrowdEvents[i].EventId);
                }
            }
        }

        private void HandleCityEventStarted(CityEventStartedEvent evt)
        {
            QueueEventTrafficSurge(evt.EventId);
        }

        private void HandleCityEventEnded(CityEventEndedEvent evt)
        {
            RemoveEventTrafficSurge(evt.EventId);
        }

        public int QueueEventTrafficSurge(string eventId)
        {
            if (!CityEventSystem.IsCrowdEvent(eventId)) return 0;
            if (_pendingBonusSpawns.ContainsKey(eventId)
                || _bonusAgentsByEvent.ContainsKey(eventId)
                || _bonusQuotaByEvent.ContainsKey(eventId)) return 0;

            int bonus = GetBonusCarsForEvent(eventId);
            if (bonus <= 0) return 0;

            int remainingCap = Mathf.Max(0, maxTotalTrafficCars - (targetTrafficCars + _bonusTargetDelta));
            int allowedBonus = Mathf.Min(bonus, remainingCap);
            if (allowedBonus <= 0) return 0;

            _pendingBonusSpawns[eventId] = allowedBonus;
            _bonusAgentsByEvent[eventId] = new List<RoadTrafficAgent>(allowedBonus);
            _bonusQuotaByEvent[eventId] = allowedBonus;
            _bonusTargetDelta += allowedBonus;
            return allowedBonus;
        }

        public int ProcessPendingBonusSpawns(int maxToSpawn = 1)
        {
            if (maxToSpawn <= 0 || _pendingBonusSpawns.Count == 0) return 0;
            PruneDestroyed();

            int spawned = 0;
            _tempEventKeys.Clear();
            foreach (var key in _pendingBonusSpawns.Keys) _tempEventKeys.Add(key);

            for (int k = 0; k < _tempEventKeys.Count && spawned < maxToSpawn; k++)
            {
                string eventId = _tempEventKeys[k];
                if (!_pendingBonusSpawns.TryGetValue(eventId, out int remaining) || remaining <= 0)
                {
                    _pendingBonusSpawns.Remove(eventId);
                    continue;
                }

                while (remaining > 0 && spawned < maxToSpawn && _agents.Count < maxTotalTrafficCars)
                {
                    var agent = SpawnSingleCar(isBonus: true, eventId: eventId);
                    if (agent == null) break;
                    remaining--;
                    spawned++;
                }

                if (remaining <= 0) _pendingBonusSpawns.Remove(eventId);
                else _pendingBonusSpawns[eventId] = remaining;
            }
            return spawned;
        }

        public int RemoveEventTrafficSurge(string eventId)
        {
            if (string.IsNullOrEmpty(eventId)) return 0;

            _pendingBonusSpawns.Remove(eventId);

            int removedAgents = 0;
            if (_bonusAgentsByEvent.TryGetValue(eventId, out var list))
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var agent = list[i];
                    if (agent != null)
                    {
                        _eventBonusAgents.Remove(agent);
                        _agents.Remove(agent);
                        DestroyAgentObject(agent.gameObject);
                        removedAgents++;
                    }
                }
                _bonusAgentsByEvent.Remove(eventId);
            }

            if (_bonusQuotaByEvent.TryGetValue(eventId, out int quota))
            {
                _bonusQuotaByEvent.Remove(eventId);
                _bonusTargetDelta = Mathf.Max(0, _bonusTargetDelta - quota);
            }
            return removedAgents;
        }

        public void ClearAllBonusTraffic()
        {
            for (int i = _eventBonusAgents.Count - 1; i >= 0; i--)
            {
                var agent = _eventBonusAgents[i];
                if (agent != null)
                {
                    _agents.Remove(agent);
                    DestroyAgentObject(agent.gameObject);
                }
            }
            _eventBonusAgents.Clear();
            _bonusAgentsByEvent.Clear();
            _pendingBonusSpawns.Clear();
            _bonusQuotaByEvent.Clear();
            _bonusTargetDelta = 0;
        }

        public void SpawnInitialTraffic()
        {
            if (carPrefabs == null || carPrefabs.Length == 0 || spawnNodes == null || spawnNodes.Count == 0) return;

            int initialLimit = Mathf.Min(targetTrafficCars, maxTotalTrafficCars);
            var candidates = CollectShuffledCandidates();
            for (int i = 0; i < candidates.Count && _agents.Count < initialLimit; i++)
            {
                var node = candidates[i];
                if (!IsClearForSpawn(node.transform.position)) continue;
                SpawnAtNode(node, isBonus: false, eventId: null);
            }
        }

        private RoadTrafficAgent SpawnSingleCar(bool isBonus, string eventId)
        {
            if (carPrefabs == null || carPrefabs.Length == 0 || spawnNodes == null || spawnNodes.Count == 0) return null;
            var candidates = CollectShuffledCandidates();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!IsClearForSpawn(candidates[i].transform.position)) continue;
                return SpawnAtNode(candidates[i], isBonus, eventId);
            }
            return null;
        }

        private List<RoadWaypointNode> CollectShuffledCandidates()
        {
            _candidateBuffer.Clear();
            for (int i = 0; i < spawnNodes.Count; i++)
            {
                if (spawnNodes[i] != null && spawnNodes[i].NextNodes.Count > 0 && !spawnNodes[i].IsStopLine)
                {
                    _candidateBuffer.Add(spawnNodes[i]);
                }
            }

            for (int i = _candidateBuffer.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var tmp = _candidateBuffer[i];
                _candidateBuffer[i] = _candidateBuffer[j];
                _candidateBuffer[j] = tmp;
            }
            return _candidateBuffer;
        }

        private RoadTrafficAgent SpawnAtNode(RoadWaypointNode node, bool isBonus, string eventId)
        {
            var prefab = carPrefabs[Random.Range(0, carPrefabs.Length)];
            if (prefab == null) return null;

            var go = Instantiate(prefab, node.transform.position, Quaternion.identity, transform);
            go.name = isBonus
                ? $"EventCar_{eventId}_{_agents.Count:00}"
                : $"FlowCar_{prefab.name}_{_agents.Count:00}";

            // Desactivar CarAIController (estacionamiento) para evitar conflicto con circulación continua
            var parkAi = go.GetComponent<CarAIController>();
            if (parkAi != null)
            {
                if (Application.isPlaying) Destroy(parkAi);
                else DestroyImmediate(parkAi);
            }

            var agent = go.GetComponent<RoadTrafficAgent>() ?? go.AddComponent<RoadTrafficAgent>();
            _agents.Add(agent);
            if (isBonus)
            {
                _eventBonusAgents.Add(agent);
                if (!string.IsNullOrEmpty(eventId))
                {
                    if (!_bonusAgentsByEvent.TryGetValue(eventId, out var list))
                    {
                        list = new List<RoadTrafficAgent>();
                        _bonusAgentsByEvent[eventId] = list;
                    }
                    list.Add(agent);
                }
            }
            agent.Initialize(node, Random.Range(4.0f, 6.5f), _agents);
            return agent;
        }

        private void PruneDestroyed()
        {
            for (int i = _agents.Count - 1; i >= 0; i--)
            {
                if (_agents[i] == null) _agents.RemoveAt(i);
            }
            for (int i = _eventBonusAgents.Count - 1; i >= 0; i--)
            {
                if (_eventBonusAgents[i] == null) _eventBonusAgents.RemoveAt(i);
            }
            foreach (var kvp in _bonusAgentsByEvent)
            {
                var list = kvp.Value;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i] == null) list.RemoveAt(i);
                }
            }
        }

        private static void DestroyAgentObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private bool IsClearForSpawn(Vector3 pos)
        {
            float minSqr = minSpawnSpacing * minSpawnSpacing;
            for (int i = 0; i < _agents.Count; i++)
            {
                if (_agents[i] == null) continue;
                Vector3 d = _agents[i].transform.position - pos;
                d.y = 0f;
                if (d.sqrMagnitude < minSqr) return false;
            }
            return true;
        }
    }
}
