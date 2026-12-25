using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.AI;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;

namespace Cuidacoches.Gameplay.World
{
    public class PoliceRaidController : MonoBehaviour
    {
        [SerializeField] private NpcArchetypeSO policeArchetype;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private int extraOfficers = 2;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<GameObject> _spawnedWaypoints = new List<GameObject>();
        private bool _subscribed;

        public int ActiveSpawnedCount => _spawned.Count;

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        public void Configure(NpcArchetypeSO archetype, Transform point = null, int officers = 2)
        {
            if (archetype != null) policeArchetype = archetype;
            if (point != null) spawnPoint = point;
            extraOfficers = Mathf.Max(1, officers);
            Subscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<CityEventStartedEvent>(HandleStarted);
            EventBus.Subscribe<CityEventEndedEvent>(HandleEnded);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<CityEventStartedEvent>(HandleStarted);
            EventBus.Unsubscribe<CityEventEndedEvent>(HandleEnded);
        }

        private void HandleStarted(CityEventStartedEvent evt)
        {
            if (evt.EventId == "event_police_raid") SpawnPatrols();
        }

        private void HandleEnded(CityEventEndedEvent evt)
        {
            if (evt.EventId == "event_police_raid") Despawn();
        }

        public int SpawnPatrols()
        {
            if (_spawned.Count > 0) return _spawned.Count;
            Vector3 basePos = spawnPoint != null ? spawnPoint.position : transform.position;
            var witnessSystem = FindFirstObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>();
            float visMult = WeatherSystem.Instance != null && WeatherSystem.Instance.State != null
                ? WeatherSystem.Instance.State.GetNpcVisionMultiplier()
                : 1f;

            for (int i = 0; i < extraOfficers; i++)
            {
                Vector3 pos = basePos + new Vector3((i - (extraOfficers - 1) * 0.5f) * 1.6f, 1f, 0f);
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "RaidPolice_" + i;
                go.transform.position = pos;
                var brain = go.AddComponent<NpcBrain>();
                if (policeArchetype != null) brain.SetArchetype(policeArchetype);

                var wpA = new GameObject("RaidPatrolA_" + i);
                wpA.transform.position = pos + new Vector3(4f, 0f, 3f);
                var wpB = new GameObject("RaidPatrolB_" + i);
                wpB.transform.position = pos + new Vector3(-4f, 0f, -3f);
                _spawnedWaypoints.Add(wpA);
                _spawnedWaypoints.Add(wpB);
                brain.SetPatrolPoints(new[] { wpA.transform, wpB.transform });

                var sensor = go.AddComponent<PerceptionSensor>();
                if (policeArchetype != null) sensor.Configure(policeArchetype.VisionRange, policeArchetype.VisionAngle, policeArchetype.HearingRadius);
                sensor.VisibilityMultiplier = visMult;
                if (witnessSystem != null) witnessSystem.RegisterSensor(sensor);

                var damageable = go.AddComponent<Damageable>();
                damageable.Configure("raid_cop_" + i, NpcRole.Police, policeArchetype != null ? policeArchetype.MaxHealth : 80f);
                go.AddComponent<PoliceAI>();
                _spawned.Add(go);
            }
            return _spawned.Count;
        }

        public void Despawn()
        {
            var witnessSystem = FindFirstObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>();
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                var go = _spawned[i];
                if (go == null) continue;
                if (witnessSystem != null)
                {
                    var sensor = go.GetComponent<PerceptionSensor>();
                    if (sensor != null) witnessSystem.UnregisterSensor(sensor);
                }
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
            _spawned.Clear();

            for (int i = _spawnedWaypoints.Count - 1; i >= 0; i--)
            {
                var wp = _spawnedWaypoints[i];
                if (wp == null) continue;
                if (Application.isPlaying) Destroy(wp);
                else DestroyImmediate(wp);
            }
            _spawnedWaypoints.Clear();
        }
    }
}
