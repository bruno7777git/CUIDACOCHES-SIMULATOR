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
        private TimeOfDaySystem _timeOfDay;
        private bool _timeOfDayLookedUp;
        private float _spawnTimer;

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
                _spawnTimer = 0f;
                SpawnRandomCar();
            }
        }

        public CarAIController GetFirstWaitingCar()
        {
            PruneDestroyed();
            for (int i = 0; i < _activeCars.Count; i++)
            {
                if (_activeCars[i].State == CarState.WaitingForSpot || _activeCars[i].State == CarState.Approaching)
                {
                    return _activeCars[i];
                }
            }
            return null;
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

            GameObject instance = chosenVehicle.Prefab != null
                ? Instantiate(chosenVehicle.Prefab)
                : CreateFallbackCarObject(chosenVehicle);

            var controller = instance.GetComponent<CarAIController>() ?? instance.AddComponent<CarAIController>();
            controller.Initialize(streetZone, chosenVehicle, chosenDriver, CountWaitingCars());
            controller.OnDespawned += HandleCarDespawned;
            _activeCars.Add(controller);
            return controller;
        }

        private void HandleCarDespawned(CarAIController car)
        {
            _activeCars.Remove(car);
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
            var visuals = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visuals.name = "Visuals";
            visuals.transform.SetParent(root.transform, false);
            visuals.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            visuals.transform.localScale = new Vector3(vehicle.WidthMeters, 1.3f, vehicle.LengthMeters);
            return root;
        }
    }
}
