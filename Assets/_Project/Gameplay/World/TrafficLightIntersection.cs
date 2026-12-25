using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.World
{
    public class TrafficLightIntersection : MonoBehaviour
    {
        [SerializeField] private string intersectionId = "corner_main";
        [SerializeField] private float redSeconds = 13f;
        [SerializeField] private float greenSeconds = 10f;
        [SerializeField] private float yellowSeconds = 3f;

        [Header("3D Signal Lamps")]
        [SerializeField] private Renderer redLamp;
        [SerializeField] private Renderer yellowLamp;
        [SerializeField] private Renderer greenLamp;

        [Header("Through Traffic")]
        [SerializeField] private GameObject[] trafficCarPrefabs;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform stopLinePoint;
        [SerializeField] private Transform exitPoint;
        [SerializeField] private float carSpacingMeters = 6.2f;
        [SerializeField] private float carSpeed = 6.5f;
        [SerializeField] private float spawnIntervalSeconds = 4.5f;
        [SerializeField] private int maxQueueCars = 3;

        private TrafficLightCycle _cycle;
        private readonly List<Transform> _queuedCars = new List<Transform>();
        private float _spawnTimer;
        private MaterialPropertyBlock _mpb;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public string IntersectionId => intersectionId;
        public TrafficLightPhase CurrentPhase => _cycle != null ? _cycle.Phase : TrafficLightPhase.Red;
        public float RemainingSeconds => _cycle != null ? _cycle.RemainingSeconds : redSeconds;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _cycle = new TrafficLightCycle(redSeconds, greenSeconds, yellowSeconds, TrafficLightPhase.Red);
            ApplyLampVisuals();
        }

        private void Start()
        {
            EventBus.Publish(new TrafficLightChangedEvent(intersectionId, _cycle.Phase, _cycle.CurrentPhaseDuration));
            if (trafficCarPrefabs != null && trafficCarPrefabs.Length > 0 && spawnPoint != null)
            {
                SpawnPassingCar();
            }
        }

        public void ConfigureForSetup(
            string id,
            Renderer red,
            Renderer yellow,
            Renderer green,
            GameObject[] prefabs,
            Transform spawn,
            Transform stopLine,
            Transform exit)
        {
            intersectionId = id;
            redLamp = red;
            yellowLamp = yellow;
            greenLamp = green;
            trafficCarPrefabs = prefabs;
            spawnPoint = spawn;
            stopLinePoint = stopLine;
            exitPoint = exit;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (_cycle == null) _cycle = new TrafficLightCycle(redSeconds, greenSeconds, yellowSeconds);
            ApplyLampVisuals();
        }

        private void Update()
        {
            if (_cycle == null) return;

            if (_cycle.Tick(Time.deltaTime))
            {
                ApplyLampVisuals();
                EventBus.Publish(new TrafficLightChangedEvent(intersectionId, _cycle.Phase, _cycle.CurrentPhaseDuration));
            }

            UpdateTrafficQueue();
        }

        private void UpdateTrafficQueue()
        {
            if (spawnPoint == null || stopLinePoint == null || exitPoint == null) return;

            PruneQueue();

            _spawnTimer += Time.deltaTime;
            if (_spawnTimer >= spawnIntervalSeconds && _queuedCars.Count < maxQueueCars)
            {
                _spawnTimer = 0f;
                SpawnPassingCar();
            }

            Vector3 dir = (exitPoint.position - spawnPoint.position).normalized;
            float stopDist = Vector3.Dot(stopLinePoint.position - spawnPoint.position, dir);
            float exitDist = Vector3.Dot(exitPoint.position - spawnPoint.position, dir);
            bool mustStop = _cycle.Phase != TrafficLightPhase.Green;

            for (int i = _queuedCars.Count - 1; i >= 0; i--)
            {
                Transform car = _queuedCars[i];
                if (car == null) continue;

                float currentDist = Vector3.Dot(car.position - spawnPoint.position, dir);
                bool beforeStopLine = currentDist < stopDist + 0.4f;
                float targetDist = exitDist + 4f;

                if (mustStop && beforeStopLine)
                {
                    float queuedLimit = stopDist - i * carSpacingMeters;
                    targetDist = Mathf.Min(targetDist, queuedLimit);
                }

                if (currentDist < targetDist)
                {
                    float nextDist = Mathf.Min(targetDist, currentDist + carSpeed * Time.deltaTime);
                    car.position = spawnPoint.position + dir * nextDist;
                    car.rotation = Quaternion.LookRotation(dir, Vector3.up);
                }

                if (currentDist >= exitDist)
                {
                    _queuedCars.RemoveAt(i);
                    Destroy(car.gameObject);
                }
            }
        }

        public GameObject SpawnPassingCarForTest() => SpawnPassingCar();

        private GameObject SpawnPassingCar()
        {
            if (trafficCarPrefabs == null || trafficCarPrefabs.Length == 0 || spawnPoint == null) return null;
            GameObject prefab = trafficCarPrefabs[Random.Range(0, trafficCarPrefabs.Length)];
            if (prefab == null) return null;

            GameObject go = Instantiate(prefab, spawnPoint.position, spawnPoint.rotation);
            string uid = System.Guid.NewGuid().ToString("N").Substring(0, 8);
            go.name = $"TrafficCar_{prefab.name}_{uid}";
            var ai = go.GetComponent<Cuidacoches.Gameplay.Vehicles.CarAIController>();
            if (ai != null)
            {
                if (Application.isPlaying) Destroy(ai);
                else DestroyImmediate(ai);
            }

            var ws = go.GetComponentInChildren<Cuidacoches.Gameplay.Parking.WindshieldZone>();
            if (ws != null)
            {
                ws.Configure($"traffic_{uid}", isAtTrafficLight: true, tipAmount: 18, dirtRenderer: ws.GetComponent<Renderer>());
            }

            _queuedCars.Add(go.transform);
            return go;
        }

        private void PruneQueue()
        {
            for (int i = _queuedCars.Count - 1; i >= 0; i--)
            {
                if (_queuedCars[i] == null) _queuedCars.RemoveAt(i);
            }
        }

        private void ApplyLampVisuals()
        {
            SetLampColor(redLamp, _cycle.Phase == TrafficLightPhase.Red ? new Color(1f, 0.15f, 0.12f) : new Color(0.22f, 0.05f, 0.05f), _cycle.Phase == TrafficLightPhase.Red);
            SetLampColor(yellowLamp, _cycle.Phase == TrafficLightPhase.Yellow ? new Color(1f, 0.85f, 0.1f) : new Color(0.24f, 0.2f, 0.04f), _cycle.Phase == TrafficLightPhase.Yellow);
            SetLampColor(greenLamp, _cycle.Phase == TrafficLightPhase.Green ? new Color(0.15f, 1f, 0.3f) : new Color(0.05f, 0.22f, 0.07f), _cycle.Phase == TrafficLightPhase.Green);
        }

        private void SetLampColor(Renderer r, Color color, bool lit)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, color);
            _mpb.SetColor(EmissionColorId, lit ? color * 2.2f : Color.black);
            r.SetPropertyBlock(_mpb);
        }
    }
}
