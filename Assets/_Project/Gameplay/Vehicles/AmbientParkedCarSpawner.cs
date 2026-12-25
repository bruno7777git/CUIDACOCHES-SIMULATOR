using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Keeps 2-4 ambient parked cars per neighborhood at dedicated slots (never reserving the
    /// player's CurbSpaceSolver). Despawn timers pause while a car is being looted/attacked.
    /// </summary>
    public class AmbientParkedCarSpawner : MonoBehaviour
    {
        private sealed class AmbientCarEntry
        {
            public CarAIController Car;
            public Transform Slot;
            public float RemainingSeconds;
        }

        [SerializeField] private string neighborhoodId = "urbano";
        [SerializeField] private Transform[] ambientSlots;
        [SerializeField] private GameObject[] carPrefabs;
        [SerializeField] private DistrictActivationManager activationManager;
        [SerializeField] private float ambientStaySeconds = 120f;

        private readonly List<AmbientCarEntry> _spawned = new List<AmbientCarEntry>();

        public string NeighborhoodId => neighborhoodId;
        public int SpawnedCount => _spawned.Count;

        public void Configure(
            string id,
            Transform[] slots,
            GameObject[] prefabs = null,
            DistrictActivationManager manager = null,
            float staySeconds = 120f)
        {
            neighborhoodId = id;
            ambientSlots = slots;
            carPrefabs = prefabs;
            activationManager = manager;
            ambientStaySeconds = Mathf.Max(1f, staySeconds);
        }

        public int TargetAmbientCountForBarrio(string barrioId)
        {
            switch (barrioId)
            {
                case "peligroso": return 4;
                case "estadio": return 3;
                case "ricos": return 3;
                default: return 2;
            }
        }

        public bool CanDespawn(CarAIController car)
        {
            if (car == null) return false;
            return !car.IsBeingLooted && !car.IsUnderTheftAttack;
        }

        public CarAIController SpawnAmbientAtSlot(Transform slot)
        {
            if (slot == null || IsSlotInUse(slot)) return null;

            GameObject instance;
            if (carPrefabs != null && carPrefabs.Length > 0)
            {
                var prefab = carPrefabs[Random.Range(0, carPrefabs.Length)];
                if (prefab != null)
                {
                    instance = Instantiate(prefab, slot.position, slot.rotation, transform);
                }
                else
                {
                    instance = CreateFallbackAmbientCar(slot);
                }
            }
            else
            {
                instance = CreateFallbackAmbientCar(slot);
            }

            var car = instance.GetComponent<CarAIController>();
            if (car == null) car = instance.AddComponent<CarAIController>();
            car.MarkAmbientParked();
            _spawned.Add(new AmbientCarEntry
            {
                Car = car,
                Slot = slot,
                RemainingSeconds = ambientStaySeconds
            });
            return car;
        }

        /// <summary>Advances stay timers; cars being looted or attacked are never despawned.</summary>
        public void TickAmbient(float deltaTime)
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                var entry = _spawned[i];
                if (entry.Car == null)
                {
                    _spawned.RemoveAt(i);
                    continue;
                }
                if (!CanDespawn(entry.Car)) continue;
                entry.RemainingSeconds -= Mathf.Max(0f, deltaTime);
                if (entry.RemainingSeconds <= 0f)
                {
                    if (Application.isPlaying) Destroy(entry.Car.gameObject);
                    else DestroyImmediate(entry.Car.gameObject);
                    _spawned.RemoveAt(i);
                }
            }
        }

        private void Update()
        {
            if (activationManager != null && !activationManager.IsActive) return;
            EnsurePopulation();
            TickAmbient(Time.deltaTime);
        }

        public void EnsurePopulation()
        {
            if (ambientSlots == null || ambientSlots.Length == 0) return;
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i].Car == null) _spawned.RemoveAt(i);
            }
            int target = TargetAmbientCountForBarrio(neighborhoodId);
            if (_spawned.Count >= target) return;

            for (int s = 0; s < ambientSlots.Length && _spawned.Count < target; s++)
            {
                var slot = ambientSlots[s];
                if (slot == null || IsSlotInUse(slot)) continue;
                SpawnAmbientAtSlot(slot);
            }
        }

        private bool IsSlotInUse(Transform slot)
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i].Slot == slot) return true;
            }
            return false;
        }

        private GameObject CreateFallbackAmbientCar(Transform slot)
        {
            var root = new GameObject("AmbientCar");
            root.transform.SetParent(transform, false);
            root.transform.position = slot.position;
            root.transform.rotation = slot.rotation;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visuals";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            visual.transform.localScale = new Vector3(1.8f, 1.2f, 4f);
            return root;
        }
    }
}
