using System.Collections.Generic;
using UnityEngine;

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
        [SerializeField] private float minSpawnSpacing = 14f;

        private readonly List<RoadTrafficAgent> _agents = new List<RoadTrafficAgent>();

        public int ActiveCount => _agents.Count;

        public void Configure(GameObject[] prefabs, List<RoadWaypointNode> nodes, int count = 14)
        {
            carPrefabs = prefabs;
            spawnNodes = nodes ?? new List<RoadWaypointNode>();
            targetTrafficCars = Mathf.Max(1, count);
        }

        private void Start()
        {
            SpawnInitialTraffic();
        }

        public void SpawnInitialTraffic()
        {
            if (carPrefabs == null || carPrefabs.Length == 0 || spawnNodes == null || spawnNodes.Count == 0) return;

            // Mezclar orden de nodos candidatos para distribuir autos en los 4 barrios
            var candidates = new List<RoadWaypointNode>();
            for (int i = 0; i < spawnNodes.Count; i++)
            {
                if (spawnNodes[i] != null && spawnNodes[i].NextNodes.Count > 0 && !spawnNodes[i].IsStopLine)
                {
                    candidates.Add(spawnNodes[i]);
                }
            }

            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }

            for (int i = 0; i < candidates.Count && _agents.Count < targetTrafficCars; i++)
            {
                var node = candidates[i];
                if (!IsClearForSpawn(node.transform.position)) continue;

                var prefab = carPrefabs[Random.Range(0, carPrefabs.Length)];
                if (prefab == null) continue;

                var go = Instantiate(prefab, node.transform.position, Quaternion.identity, transform);
                go.name = $"FlowCar_{prefab.name}_{_agents.Count:00}";

                // Desactivar CarAIController (estacionamiento) para evitar conflicto con circulación continua
                var parkAi = go.GetComponent<CarAIController>();
                if (parkAi != null) Destroy(parkAi);

                var agent = go.GetComponent<RoadTrafficAgent>() ?? go.AddComponent<RoadTrafficAgent>();
                _agents.Add(agent);
                agent.Initialize(node, Random.Range(4.0f, 6.5f), _agents);
            }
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
