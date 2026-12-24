using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>Hysteresis gate: activate within 95 m, only deactivate beyond 108 m.</summary>
    public static class DistrictActivationEvaluator
    {
        public static bool ShouldBeActive(bool currentlyActive, float distanceMeters, float activateRadius = 95f, float deactivateRadius = 108f)
        {
            if (currentlyActive)
            {
                return distanceMeters <= deactivateRadius;
            }
            return distanceMeters <= activateRadius;
        }
    }

    /// <summary>
    /// Activates/deactivates a neighborhood's physical simulation (spawners/roots) based on the
    /// player distance, publishing NeighborhoodEnteredEvent when the barrio becomes active.
    /// </summary>
    public class DistrictActivationManager : MonoBehaviour
    {
        [SerializeField] private string neighborhoodId = "urbano";
        [SerializeField] private Transform player;
        [SerializeField] private float activateRadius = 95f;
        [SerializeField] private float deactivateRadius = 108f;
        [SerializeField] private GameObject[] neighborhoodRoots;
        [SerializeField] private TrafficSpawner[] trafficSpawners;

        public string NeighborhoodId => neighborhoodId;
        public bool IsActive { get; private set; }
        public float DistanceToPlayerMeters { get; private set; }
        public int ActivationCount { get; private set; }

        public void Configure(
            string id,
            Transform playerTransform,
            float activate = 95f,
            float deactivate = 108f,
            GameObject[] roots = null,
            TrafficSpawner[] spawners = null)
        {
            neighborhoodId = id;
            player = playerTransform;
            activateRadius = Mathf.Max(1f, activate);
            deactivateRadius = Mathf.Max(activateRadius, deactivate);
            neighborhoodRoots = roots;
            trafficSpawners = spawners;
        }

        private void OnValidate()
        {
            activateRadius = Mathf.Max(1f, activateRadius);
            deactivateRadius = Mathf.Max(activateRadius, deactivateRadius);
        }

        public void EvaluateDistance(float distanceMeters)
        {
            DistanceToPlayerMeters = distanceMeters;
            bool next = DistrictActivationEvaluator.ShouldBeActive(IsActive, distanceMeters, activateRadius, deactivateRadius);
            if (next == IsActive) return;
            IsActive = next;
            ApplyActiveState();
            if (next)
            {
                ActivationCount++;
                EventBus.Publish(new NeighborhoodEnteredEvent(neighborhoodId));
            }
        }

        public void SetActiveImmediate(bool active)
        {
            if (IsActive == active) return;
            IsActive = active;
            ApplyActiveState();
            if (active)
            {
                ActivationCount++;
                EventBus.Publish(new NeighborhoodEnteredEvent(neighborhoodId));
            }
        }

        private void ApplyActiveState()
        {
            if (trafficSpawners != null)
            {
                for (int i = 0; i < trafficSpawners.Length; i++)
                {
                    if (trafficSpawners[i] != null) trafficSpawners[i].enabled = IsActive;
                }
            }
            if (neighborhoodRoots != null)
            {
                for (int i = 0; i < neighborhoodRoots.Length; i++)
                {
                    if (neighborhoodRoots[i] != null) neighborhoodRoots[i].SetActive(IsActive);
                }
            }
        }

        private void Update()
        {
            if (player == null)
            {
                var playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject != null) player = playerObject.transform;
            }
            if (player == null) return;
            EvaluateDistance(Vector3.Distance(player.position, transform.position));
        }
    }
}
