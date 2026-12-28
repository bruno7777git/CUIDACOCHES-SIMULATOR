using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Vehicles
{
    public class TrafficSpawner : MonoBehaviour
    {
        [SerializeField] private StreetZone streetZone;
        [SerializeField] private float spawnIntervalSeconds = 4.5f;
        [SerializeField] private int maxWaitingCars = 2;
        [SerializeField] private int maxActiveCars = 8;

        private readonly List<CarAIController> _activeCars = new List<CarAIController>();
        private readonly List<CarAIController> _waitingBuffer = new List<CarAIController>();
        private TimeOfDaySystem _timeOfDay;
        private bool _timeOfDayLookedUp;
        private float _spawnTimer;

        private const float MinWaitSlotCurbMeters = 2.0f;
        private const float MinSpawnBumperGapMeters = 2.2f;

        public IReadOnlyList<CarAIController> ActiveCars => _activeCars;
        public StreetZone Zone => streetZone;
        public float FallbackSpawnIntervalSeconds => spawnIntervalSeconds;
        public int MaxWaitingCars => maxWaitingCars;

        public void ConfigureForSetup(StreetZone zone)
        {
            streetZone = zone;
        }

        public static float ComputeBaseIntervalFromRate(float carsPerMinute, float fallbackInterval = 4.5f)
        {
            if (carsPerMinute <= 0f || float.IsNaN(carsPerMinute) || float.IsInfinity(carsPerMinute))
            {
                return Mathf.Clamp(fallbackInterval, 2.5f, 8.0f);
            }
            return Mathf.Clamp(60f / carsPerMinute, 2.5f, 8.0f);
        }

        private float ResolveBaseIntervalSeconds()
        {
            if (streetZone != null && streetZone.Config != null)
            {
                var rates = streetZone.Config.BaseTrafficRateByBlock;
                if (rates != null && rates.Length > 0)
                {
                    if (!_timeOfDayLookedUp && _timeOfDay == null)
                    {
                        _timeOfDay = FindAnyObjectByType<TimeOfDaySystem>();
                        _timeOfDayLookedUp = true;
                    }
                    int idx = 0;
                    if (_timeOfDay != null && _timeOfDay.Clock != null)
                    {
                        idx = (int)_timeOfDay.Clock.CurrentBlock;
                    }
                    idx = Mathf.Clamp(idx, 0, rates.Length - 1);
                    return ComputeBaseIntervalFromRate(rates[idx], spawnIntervalSeconds);
                }
            }
            return Mathf.Clamp(spawnIntervalSeconds, 2.5f, 8.0f);
        }

        public void ConfigureLimits(float intervalSeconds, int maxWaiting, int maxActive)
        {
            spawnIntervalSeconds = Mathf.Max(0.5f, intervalSeconds);
            maxWaitingCars = Mathf.Max(1, maxWaiting);
            maxActiveCars = Mathf.Max(1, maxActive);
        }

        public void GetEffectiveSpawnLimits(
            float trafficMult,
            out int effectiveMaxWaiting,
            out int effectiveMaxActive,
            out float effectiveInterval)
        {
            float scaleMult = Mathf.Max(1f, trafficMult);
            effectiveMaxWaiting = Mathf.Clamp(
                Mathf.RoundToInt(maxWaitingCars * Mathf.Sqrt(scaleMult)),
                maxWaitingCars,
                3);
            effectiveMaxActive = Mathf.Clamp(
                Mathf.RoundToInt(maxActiveCars * scaleMult),
                maxActiveCars,
                14);
            float baseInterval = ResolveBaseIntervalSeconds();
            effectiveInterval = Mathf.Max(2.0f, baseInterval / Mathf.Max(0.1f, trafficMult));
        }

        private void Start()
        {
            _timeOfDay = FindAnyObjectByType<TimeOfDaySystem>();
            _timeOfDayLookedUp = true;
            _spawnTimer = ResolveBaseIntervalSeconds() * 0.85f;
        }

        private void Update()
        {
            PruneDestroyed();
            if (streetZone == null || streetZone.Config == null) return;

            RefreshWaitingQueuePositions();

            string neighborhoodId = streetZone.Config.NeighborhoodId;
            float trafficMult = !string.IsNullOrEmpty(neighborhoodId)
                ? CityEventSystem.GetTrafficMultiplierForZone(streetZone.ZoneId, neighborhoodId)
                : CityEventSystem.GetTrafficMultiplierForZone(streetZone.ZoneId);

            GetEffectiveSpawnLimits(trafficMult, out int effectiveMaxWaiting, out int effectiveMaxActive, out float effectiveInterval);

            if (_activeCars.Count >= effectiveMaxActive) return;
            if (CountWaitingCars() >= effectiveMaxWaiting) return;
            _spawnTimer += Time.deltaTime;
            if (_spawnTimer >= effectiveInterval)
            {
                if (SpawnRandomCar() != null)
                {
                    _spawnTimer = 0f;
                }
                else
                {
                    // Reintentar pronto cuando se libere espacio en la cuadra
                    _spawnTimer = effectiveInterval * 0.65f;
                }
            }
        }

        public CarAIController GetFirstWaitingCar()
        {
            PruneDestroyed();
            CarAIController best = null;
            float bestZ = float.NegativeInfinity;
            for (int i = 0; i < _activeCars.Count; i++)
            {
                var car = _activeCars[i];
                if (car.State == CarState.WaitingForSpot || car.State == CarState.Approaching)
                {
                    float z = car.GetCurrentCurbMetersUnclamped();
                    if (best == null || z > bestZ)
                    {
                        best = car;
                        bestZ = z;
                    }
                }
            }
            return best;
        }

        public void RegisterActiveCarForTest(CarAIController car)
        {
            if (car != null && !_activeCars.Contains(car))
            {
                _activeCars.Add(car);
            }
        }

        public bool HasActivelyManeuveringCar()
        {
            for (int i = 0; i < _activeCars.Count; i++)
            {
                var car = _activeCars[i];
                if (car == null) continue;
                if (car.State == CarState.ValetActive || car.State == CarState.GuidedExiting)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Reasigna dinámicamente las posiciones de espera de todos los autos en cola,
        /// ordenándolos del más adelantado al más atrasado con separación real bumper-a-bumper.
        /// Evita reutilizar el mismo slot cuando el auto de adelante se estaciona o se va.
        /// Se congela mientras el jugador está estacionando (ValetActive) o guiando una salida (GuidedExiting).
        /// </summary>
        public void RefreshWaitingQueuePositions()
        {
            if (streetZone == null) return;
            PruneDestroyed();
            if (HasActivelyManeuveringCar()) return;

            _waitingBuffer.Clear();
            for (int i = 0; i < _activeCars.Count; i++)
            {
                var car = _activeCars[i];
                if (car != null && (car.State == CarState.WaitingForSpot || car.State == CarState.Approaching))
                {
                    _waitingBuffer.Add(car);
                }
            }
            if (_waitingBuffer.Count == 0) return;

            // Ordenar por posición a lo largo del carril (el más adelantado primero)
            _waitingBuffer.Sort((a, b) =>
            {
                float za = a.GetCurrentCurbMetersUnclamped();
                float zb = b.GetCurrentCurbMetersUnclamped();
                return zb.CompareTo(za);
            });

            float frontZ = ComputeFrontQueueMeters(streetZone.CurbLengthMeters);
            float prevTargetZ = frontZ;
            float prevLength = 0f;

            for (int i = 0; i < _waitingBuffer.Count; i++)
            {
                var car = _waitingBuffer[i];
                float carLength = VehicleHitboxUtility.GetVehicleLength(car);
                float targetZ;
                if (i == 0)
                {
                    targetZ = frontZ;
                }
                else
                {
                    float requiredCenterGap = (prevLength + carLength) * 0.5f + CarAIController.MinQueueBumperGapMeters;
                    targetZ = prevTargetZ - requiredCenterGap;
                }

                car.SetWaitTargetMeters(targetZ);
                prevTargetZ = targetZ;
                prevLength = carLength;
            }
        }

        public CarAIController SpawnRandomCar()
        {
            if (streetZone == null || streetZone.Config == null) return null;
            var vehicles = streetZone.Config.VehiclePool;
            var drivers = streetZone.Config.DriverPool;
            if (vehicles == null || vehicles.Length == 0 || drivers == null || drivers.Length == 0) return null;

            VehicleArchetypeSO chosenVehicle = vehicles[Random.Range(0, vehicles.Length)];
            DriverProfileSO chosenDriver = drivers[Random.Range(0, drivers.Length)];
            if (chosenVehicle == null || chosenDriver == null) return null;

            RefreshWaitingQueuePositions();

            if (!TryComputeNextQueuePlacement(chosenVehicle, out float targetWaitZ, out float spawnZ))
            {
                return null;
            }

            Vector3 spawnWorldPos = streetZone.CurbMetersToWorld(spawnZ, streetZone.LaneOffsetX);
            if (!IsSpawnPositionClear(spawnWorldPos, chosenVehicle))
            {
                return null;
            }

            GameObject instance = chosenVehicle.Prefab != null
                ? Instantiate(chosenVehicle.Prefab)
                : CreateFallbackCarObject(chosenVehicle);

            var controller = instance.GetComponent<CarAIController>() ?? instance.AddComponent<CarAIController>();
            controller.SetPeerCarsProvider(_activeCars);
            controller.Initialize(streetZone, chosenVehicle, chosenDriver, CountWaitingCars());
            controller.SetWaitTargetMeters(targetWaitZ);
            controller.SetInitialSpawnMeters(spawnZ);
            controller.OnDespawned += HandleCarDespawned;
            _activeCars.Add(controller);
            RefreshWaitingQueuePositions();
            return controller;
        }

        private static float ComputeFrontQueueMeters(float curbLengthMeters)
        {
            float maxWaitZ = Mathf.Max(3.0f, curbLengthMeters - 5.5f);
            return Mathf.Min(20.0f, maxWaitZ);
        }

        private bool TryComputeNextQueuePlacement(VehicleArchetypeSO nextVehicle, out float targetWaitZ, out float spawnZ)
        {
            float frontZ = ComputeFrontQueueMeters(streetZone.CurbLengthMeters);
            float nextLen = nextVehicle != null && nextVehicle.LengthMeters > 0.1f
                ? nextVehicle.LengthMeters
                : VehicleHitboxUtility.DefaultLengthMeters;

            CarAIController tailCar = null;
            float tailTargetZ = float.PositiveInfinity;
            float minCurrentZ = float.PositiveInfinity;

            for (int i = 0; i < _activeCars.Count; i++)
            {
                var car = _activeCars[i];
                if (car == null) continue;
                if (car.State != CarState.WaitingForSpot && car.State != CarState.Approaching) continue;

                float curZ = car.GetCurrentCurbMetersUnclamped();
                if (curZ < minCurrentZ) minCurrentZ = curZ;

                if (car.WaitTargetCurbMeters < tailTargetZ)
                {
                    tailTargetZ = car.WaitTargetCurbMeters;
                    tailCar = car;
                }
            }

            if (tailCar == null)
            {
                targetWaitZ = frontZ;
                spawnZ = Mathf.Max(-8f, targetWaitZ - 10f);
                return true;
            }

            float tailLen = VehicleHitboxUtility.GetVehicleLength(tailCar);
            float requiredCenterGap = (tailLen + nextLen) * 0.5f + CarAIController.MinQueueBumperGapMeters;
            targetWaitZ = tailTargetZ - requiredCenterGap;
            if (targetWaitZ < MinWaitSlotCurbMeters)
            {
                spawnZ = 0f;
                return false;
            }

            float desiredSpawnZ = targetWaitZ - 10f;
            float behindCurrentTailZ = minCurrentZ - ((tailLen + nextLen) * 0.5f + MinSpawnBumperGapMeters);
            spawnZ = Mathf.Min(desiredSpawnZ, behindCurrentTailZ);
            return true;
        }

        private bool IsSpawnPositionClear(Vector3 spawnWorldPos, VehicleArchetypeSO vehicle)
        {
            if (streetZone == null) return false;

            Vector3 laneFwd = streetZone.GetCurbForward();
            laneFwd.y = 0f;
            float myLen = vehicle != null && vehicle.LengthMeters > 0.1f ? vehicle.LengthMeters : VehicleHitboxUtility.DefaultLengthMeters;
            float myWidth = vehicle != null && vehicle.WidthMeters > 0.1f ? vehicle.WidthMeters : VehicleHitboxUtility.DefaultWidthMeters;

            for (int i = 0; i < _activeCars.Count; i++)
            {
                var other = _activeCars[i];
                if (other == null || other.State == CarState.Despawned) continue;

                float otherLen = VehicleHitboxUtility.GetVehicleLength(other);
                float otherWidth = VehicleHitboxUtility.GetVehicleWidth(other);
                if (VehicleHitboxUtility.AreVehiclesTooCloseOnLane(
                    spawnWorldPos,
                    laneFwd,
                    myLen,
                    myWidth,
                    other.transform.position,
                    otherLen,
                    otherWidth,
                    MinSpawnBumperGapMeters))
                {
                    return false;
                }
            }

            // Evitar spawnear encima de autos de tránsito continuo cercanos
            var roadAgents = FindObjectsByType<RoadTrafficAgent>();
            for (int i = 0; i < roadAgents.Length; i++)
            {
                var agent = roadAgents[i];
                if (agent == null) continue;
                if (VehicleHitboxUtility.AreVehiclesTooCloseOnLane(
                    spawnWorldPos,
                    laneFwd,
                    myLen,
                    myWidth,
                    agent.transform.position,
                    VehicleHitboxUtility.DefaultLengthMeters,
                    VehicleHitboxUtility.DefaultWidthMeters,
                    MinSpawnBumperGapMeters))
                {
                    return false;
                }
            }

            return true;
        }

        private void HandleCarDespawned(CarAIController car)
        {
            _activeCars.Remove(car);
            RefreshWaitingQueuePositions();
        }

        private int CountWaitingCars()
        {
            int count = 0;
            for (int i = 0; i < _activeCars.Count; i++)
            {
                if (_activeCars[i].State == CarState.WaitingForSpot || _activeCars[i].State == CarState.Approaching)
                {
                    count++;
                }
            }
            return count;
        }

        private void PruneDestroyed()
        {
            for (int i = _activeCars.Count - 1; i >= 0; i--)
            {
                if (_activeCars[i] == null) _activeCars.RemoveAt(i);
            }
        }

        private static GameObject CreateFallbackCarObject(VehicleArchetypeSO vehicle)
        {
            var root = new GameObject($"Car_{vehicle.Id}");
            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(vehicle.WidthMeters, 1.35f, vehicle.LengthMeters);
            box.center = new Vector3(0f, 0.675f, 0f);

            var visuals = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visuals.name = "Visuals";
            var visualCol = visuals.GetComponent<Collider>();
            if (visualCol != null)
            {
                if (Application.isPlaying) Object.Destroy(visualCol);
                else Object.DestroyImmediate(visualCol);
            }
            visuals.transform.SetParent(root.transform, false);
            visuals.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            visuals.transform.localScale = new Vector3(vehicle.WidthMeters, 1.3f, vehicle.LengthMeters);
            return root;
        }
    }
}
