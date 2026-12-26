using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>
    /// Spawnea y gestiona la multitud de peatones/hinchas/clientes alrededor de la StreetZone
    /// objetivo cuando se activa un evento multitudinario (partido, recital, boliche).
    /// </summary>
    public class EventCrowdController : MonoBehaviour
    {
        public sealed class CrowdNpcEntry
        {
            public GameObject Instance;
            public string EventId;
            public string TargetZoneId;
            public Vector3 OriginCenter;
            public Vector3 TargetPoint;
            public float MoveSpeed;
            public float WaitTimer;
            public Color TintColor;
        }

        [SerializeField] private GameObject[] crowdPrefabs;
        [SerializeField] private int maxTotalCrowdNpcs = 24;
        [SerializeField] private float minSpawnRadius = 4f;
        [SerializeField] private float maxSpawnRadius = 15f;
        [SerializeField] private float wanderRadius = 12f;
        [SerializeField] private float navMeshSampleDistance = 4f;
        [SerializeField] private float minWalkSpeed = 1.1f;
        [SerializeField] private float maxWalkSpeed = 2.2f;

        private readonly List<CrowdNpcEntry> _entries = new List<CrowdNpcEntry>();
        private readonly Dictionary<string, int> _countByEvent = new Dictionary<string, int>();
        private bool _subscribed;

        private static readonly Color MatchDayYellow = new Color(0.95f, 0.80f, 0.12f);
        private static readonly Color MatchDayBlue = new Color(0.10f, 0.35f, 0.88f);
        private static readonly Color NightclubViolet = new Color(0.68f, 0.22f, 0.96f);
        private static readonly Color ConcertOrange = new Color(1.0f, 0.45f, 0.10f);
        private static readonly Color DefaultCrowdColor = new Color(0.75f, 0.78f, 0.82f);

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");

        public int MaxTotalCrowdNpcs
        {
            get => maxTotalCrowdNpcs;
            set => maxTotalCrowdNpcs = Mathf.Max(0, value);
        }

        public int ActiveCrowdCount
        {
            get
            {
                PruneDestroyed();
                return _entries.Count;
            }
        }

        public IReadOnlyList<CrowdNpcEntry> Entries => _entries;

        public void Configure(GameObject[] prefabs = null, int maxTotal = 24)
        {
            if (prefabs != null) crowdPrefabs = prefabs;
            maxTotalCrowdNpcs = Mathf.Max(0, maxTotal);
        }

        public static int GetTargetCrowdSizeForEvent(string eventId)
        {
            switch (eventId)
            {
                case "event_match_day": return 14;
                case "event_concert": return 12;
                case "event_nightclub": return 10;
                default: return 8;
            }
        }

        public static Color GetEventColor(string eventId, int index = 0)
        {
            switch (eventId)
            {
                case "event_match_day":
                    return (index & 1) == 0 ? MatchDayYellow : MatchDayBlue;
                case "event_nightclub":
                    return NightclubViolet;
                case "event_concert":
                    return ConcertOrange;
                default:
                    return DefaultCrowdColor;
            }
        }

        public int GetCrowdCountForEvent(string eventId)
        {
            PruneDestroyed();
            if (string.IsNullOrEmpty(eventId)) return 0;
            return _countByEvent.TryGetValue(eventId, out int count) ? count : 0;
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Start()
        {
            SyncWithActiveEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            ClearAllCrowd();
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
                var def = activeCrowdEvents[i];
                if (def == null) continue;
                TrySpawnCrowdForZone(def.EventId, def.TargetZoneId);
            }
        }

        private void HandleCityEventStarted(CityEventStartedEvent evt)
        {
            if (!CityEventSystem.IsCrowdEvent(evt.EventId)) return;
            TrySpawnCrowdForZone(evt.EventId, evt.ZoneId);
        }

        private void HandleCityEventEnded(CityEventEndedEvent evt)
        {
            if (string.IsNullOrEmpty(evt.EventId)) return;
            ClearCrowdForEvent(evt.EventId);
        }

        private int TrySpawnCrowdForZone(string eventId, string targetZoneId)
        {
            var zone = FindTargetZone(eventId, targetZoneId);
            if (zone == null) return 0;
            Vector3 center = zone.CurbOrigin != null ? zone.CurbOrigin.position : zone.transform.position;
            return SpawnCrowdForEvent(eventId, zone.ZoneId, center);
        }

        public int SpawnCrowdForEvent(string eventId, string targetZoneId, Vector3 center)
        {
            PruneDestroyed();
            if (string.IsNullOrEmpty(eventId) || !CityEventSystem.IsCrowdEvent(eventId)) return 0;
            if (GetCrowdCountForEvent(eventId) > 0) return 0;

            int budget = Mathf.Max(0, maxTotalCrowdNpcs - _entries.Count);
            int desired = GetTargetCrowdSizeForEvent(eventId);
            int toSpawn = Mathf.Min(desired, budget);
            if (toSpawn <= 0) return 0;

            int spawned = 0;
            float angleStep = 360f / toSpawn;
            for (int i = 0; i < toSpawn; i++)
            {
                float angleRad = (angleStep * i + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                float radius = Random.Range(minSpawnRadius, maxSpawnRadius);
                Vector3 candidate = center + new Vector3(Mathf.Cos(angleRad) * radius, 0f, Mathf.Sin(angleRad) * radius);
                Vector3 spawnPos = SampleWalkablePosition(candidate, center.y);
                Color tint = GetEventColor(eventId, i);

                GameObject go = CreateCrowdNpc(eventId, i, spawnPos, tint);
                var entry = new CrowdNpcEntry
                {
                    Instance = go,
                    EventId = eventId,
                    TargetZoneId = targetZoneId,
                    OriginCenter = center,
                    TargetPoint = PickNextPoint(center),
                    MoveSpeed = Random.Range(minWalkSpeed, maxWalkSpeed),
                    WaitTimer = Random.Range(0f, 1.8f),
                    TintColor = tint
                };
                _entries.Add(entry);
                spawned++;
            }

            if (spawned > 0)
            {
                _countByEvent[eventId] = spawned;
            }
            return spawned;
        }

        public int ClearCrowdForEvent(string eventId)
        {
            if (string.IsNullOrEmpty(eventId)) return 0;
            int removed = 0;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                if (entry == null)
                {
                    _entries.RemoveAt(i);
                    continue;
                }
                if (entry.EventId != eventId) continue;
                DestroyNpcObject(entry.Instance);
                _entries.RemoveAt(i);
                removed++;
            }
            _countByEvent.Remove(eventId);
            return removed;
        }

        public void ClearAllCrowd()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i] != null)
                {
                    DestroyNpcObject(_entries[i].Instance);
                }
            }
            _entries.Clear();
            _countByEvent.Clear();
        }

        private void Update()
        {
            TickCrowdMovement(Time.deltaTime);
        }

        public void TickCrowdMovement(float deltaTime)
        {
            if (deltaTime <= 0f || _entries.Count == 0) return;
            PruneDestroyed();

            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry == null || entry.Instance == null) continue;

                if (entry.WaitTimer > 0f)
                {
                    entry.WaitTimer -= deltaTime;
                    continue;
                }

                Transform t = entry.Instance.transform;
                Vector3 current = t.position;
                Vector3 target = new Vector3(entry.TargetPoint.x, current.y, entry.TargetPoint.z);
                Vector3 delta = target - current;
                delta.y = 0f;

                if (delta.sqrMagnitude <= 0.25f)
                {
                    entry.TargetPoint = PickNextPoint(entry.OriginCenter);
                    entry.WaitTimer = Random.Range(0.8f, 3.0f);
                    continue;
                }

                t.position = Vector3.MoveTowards(current, target, entry.MoveSpeed * deltaTime);
                Quaternion lookRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                t.rotation = Quaternion.Slerp(t.rotation, lookRot, Mathf.Clamp01(deltaTime * 6f));
            }
        }

        private Vector3 PickNextPoint(Vector3 origin)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(minSpawnRadius * 0.6f, wanderRadius);
            Vector3 candidate = origin + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            return SampleWalkablePosition(candidate, origin.y);
        }

        private Vector3 SampleWalkablePosition(Vector3 candidate, float fallbackY)
        {
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, navMeshSampleDistance, NavMesh.AllAreas))
            {
                return hit.position;
            }
            return new Vector3(candidate.x, fallbackY, candidate.z);
        }

        private GameObject CreateCrowdNpc(string eventId, int index, Vector3 position, Color tint)
        {
            GameObject prefab = null;
            if (crowdPrefabs != null && crowdPrefabs.Length > 0)
            {
                prefab = crowdPrefabs[Random.Range(0, crowdPrefabs.Length)];
            }

            GameObject root;
            if (prefab != null)
            {
                root = Instantiate(prefab, position, Quaternion.identity, transform);
                root.name = $"Crowd_{eventId}_{index:00}";
            }
            else
            {
                root = new GameObject($"Crowd_{eventId}_{index:00}");
                root.transform.SetParent(transform, false);
                root.transform.position = position;

                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Visual";
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                body.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);

                var col = body.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                var renderer = body.GetComponent<Renderer>();
                if (renderer != null)
                {
                    var mpb = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorPropId, tint);
                    mpb.SetColor(ColorPropId, tint);
                    renderer.SetPropertyBlock(mpb);
                }
            }

            return root;
        }

        private static StreetZone FindTargetZone(string eventId, string targetZoneId)
        {
            var zones = FindObjectsByType<StreetZone>();
            if (zones == null || zones.Length == 0) return null;

            if (!string.IsNullOrEmpty(targetZoneId))
            {
                for (int i = 0; i < zones.Length; i++)
                {
                    if (zones[i] != null && zones[i].ZoneId == targetZoneId)
                    {
                        return zones[i];
                    }
                }
            }

            string preferredNeighborhood = CityEventSystem.GetNeighborhoodForEvent(eventId);
            if (!string.IsNullOrEmpty(preferredNeighborhood))
            {
                for (int i = 0; i < zones.Length; i++)
                {
                    var z = zones[i];
                    if (z != null && z.Config != null &&
                        string.Equals(z.Config.NeighborhoodId, preferredNeighborhood, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return z;
                    }
                }
            }

            return null;
        }

        private void PruneDestroyed()
        {
            bool changed = false;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i] == null || _entries[i].Instance == null)
                {
                    _entries.RemoveAt(i);
                    changed = true;
                }
            }
            if (!changed) return;

            _countByEvent.Clear();
            for (int i = 0; i < _entries.Count; i++)
            {
                string id = _entries[i].EventId;
                if (string.IsNullOrEmpty(id)) continue;
                _countByEvent.TryGetValue(id, out int count);
                _countByEvent[id] = count + 1;
            }
        }

        private static void DestroyNpcObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }
}
