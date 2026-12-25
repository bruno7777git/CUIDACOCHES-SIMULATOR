using System;
using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Empire
{
    /// <summary>
    /// Simulacion remota de cuadras con empleados: corre solo en tiempo real jugado, se pausa
    /// ante saltos de tiempo (dormir/carcel), modela vagancia de Slacker y afano de Skimmer.
    /// </summary>
    public sealed class StreetIncomeSimulator : IStreetIncomeSimulator
    {
        public const float DefaultTickIntervalSeconds = 10f;
        public const int DefaultBaseExpectedCarsPerTick = 3;
        public const float DefaultBaseTipPerCar = 10f;
        public const float SlackerSlackChance = 0.65f;
        public const float MinSkimFraction = 0.25f;
        public const float MaxSkimFraction = 0.50f;
        private const int MaxTicksPerCall = 64;

        private readonly WorkerRosterState _roster;
        private readonly Dictionary<string, StreetZone> _zones = new Dictionary<string, StreetZone>();
        private readonly Dictionary<string, NeighborhoodConfigSO> _neighborhoods = new Dictionary<string, NeighborhoodConfigSO>();
        private float _tickAccumulator;

        public float TickIntervalSeconds { get; set; } = DefaultTickIntervalSeconds;
        public int BaseExpectedCarsPerTick { get; set; } = DefaultBaseExpectedCarsPerTick;
        public float BaseTipPerCar { get; set; } = DefaultBaseTipPerCar;
        public Func<int> DayProvider { get; set; }
        public Func<TimeBlock> TimeBlockProvider { get; set; }
        public Func<float> HourProvider { get; set; }
        public Func<float> RngProvider { get; set; }
        public Func<StreetZone, bool> IsZoneRemote { get; set; }

        public StreetIncomeSimulator(
            WorkerRosterState roster,
            IEnumerable<StreetZone> zones = null,
            IEnumerable<NeighborhoodConfigSO> neighborhoods = null)
        {
            _roster = roster ?? new WorkerRosterState();
            ConfigureZones(zones);
            ConfigureNeighborhoods(neighborhoods);
        }

        public void ConfigureZones(IEnumerable<StreetZone> zones)
        {
            _zones.Clear();
            if (zones == null) return;
            foreach (var zone in zones)
            {
                if (zone != null && !string.IsNullOrEmpty(zone.ZoneId)) _zones[zone.ZoneId] = zone;
            }
        }

        public void ConfigureNeighborhoods(IEnumerable<NeighborhoodConfigSO> neighborhoods)
        {
            _neighborhoods.Clear();
            if (neighborhoods == null) return;
            foreach (var neighborhood in neighborhoods)
            {
                if (neighborhood != null && !string.IsNullOrEmpty(neighborhood.NeighborhoodId))
                {
                    _neighborhoods[neighborhood.NeighborhoodId] = neighborhood;
                }
            }
        }

        public void TickRemoteSimulation(float realTimeDeltaSeconds, bool isPausedForTimeSkip)
        {
            if (isPausedForTimeSkip) return;
            if (realTimeDeltaSeconds <= 0f || float.IsNaN(realTimeDeltaSeconds) || float.IsInfinity(realTimeDeltaSeconds)) return;

            float interval = Mathf.Max(0.1f, TickIntervalSeconds);
            _tickAccumulator += realTimeDeltaSeconds;
            int ticks = 0;
            while (_tickAccumulator >= interval && ticks < MaxTicksPerCall)
            {
                _tickAccumulator -= interval;
                ticks++;
                ProcessTick();
            }
            if (_tickAccumulator >= interval) _tickAccumulator = interval;
        }

        private void ProcessTick()
        {
            if (_roster == null) return;
            int day = DayProvider != null ? DayProvider() : 1;
            TimeBlock block = TimeBlockProvider != null ? TimeBlockProvider() : TimeBlock.Morning;
            var workers = _roster.Workers;
            for (int i = 0; i < workers.Count; i++)
            {
                var worker = workers[i];
                if (worker == null || !worker.IsAssigned) continue;
                if (!_zones.TryGetValue(worker.AssignedZoneId, out var zone) || zone == null) continue;
                if (IsZoneRemote != null && !IsZoneRemote(zone)) continue;
                NeighborhoodConfigSO neighborhood = null;
                if (zone.Config != null && !string.IsNullOrEmpty(zone.Config.NeighborhoodId))
                {
                    _neighborhoods.TryGetValue(zone.Config.NeighborhoodId, out neighborhood);
                }
                float trafficMult = StadiumEventCalendar.GetEffectiveTrafficMultiplier(neighborhood, day, block);
                float tipMult = StadiumEventCalendar.GetEffectiveTipMultiplier(neighborhood, day);
                float slackRoll = RngProvider != null ? RngProvider() : UnityEngine.Random.value;
                SimulateWorkerStep(worker, trafficMult, tipMult, slackRoll);
            }
        }

        public void SimulateWorkerStep(WorkerRecord worker, float trafficMult, float tipMult, float slackRoll01)
        {
            if (worker == null || !worker.IsAssigned) return;

            float hour = HourProvider != null ? HourProvider() : 0f;
            bool suppressionActive = worker.SlackingSuppressedUntilHour > 0f && hour < worker.SlackingSuppressedUntilHour;
            bool slacks = worker.Personality == WorkerPersonality.Slacker && !suppressionActive && slackRoll01 < SlackerSlackChance;

            int expectedCars = Mathf.Max(1, Mathf.RoundToInt(BaseExpectedCarsPerTick * Mathf.Max(0.01f, trafficMult)));
            int tipPerCar = Mathf.Max(1, Mathf.RoundToInt(BaseTipPerCar * Mathf.Max(0.01f, tipMult)));
            int expectedPlayerCash = Mathf.RoundToInt(expectedCars * tipPerCar * Mathf.Clamp01(worker.PlayerShare));

            worker.ExpectedCarsToday += expectedCars;
            worker.ExpectedCashToday += expectedPlayerCash;

            if (slacks)
            {
                bool wasSlacking = worker.WorkState == WorkerWorkState.Slacking;
                worker.WorkState = WorkerWorkState.Slacking;
                if (!wasSlacking)
                {
                    EventBus.Publish(new WorkerSlackDetectedEvent(worker.WorkerId, worker.AssignedZoneId));
                }
                return;
            }

            worker.WorkState = WorkerWorkState.Working;
            worker.ParkedCarsToday += expectedCars;

            if (worker.Personality == WorkerPersonality.Skimmer)
            {
                float skimFraction = GetSkimFraction(worker.WorkerId);
                int skimmed = Mathf.Clamp(Mathf.RoundToInt(expectedPlayerCash * skimFraction), 0, expectedPlayerCash);
                worker.SkimmedCash += skimmed;
                worker.DeclaredCash += expectedPlayerCash - skimmed;
            }
            else
            {
                worker.DeclaredCash += expectedPlayerCash;
            }
        }

        /// <summary>Fraccion estable de afano por Skimmer, entre 25% y 50% de la parte del jugador.</summary>
        public static float GetSkimFraction(string workerId)
        {
            int bucket = StableHash(string.IsNullOrEmpty(workerId) ? "worker" : workerId) % 26;
            return MinSkimFraction + bucket * 0.01f;
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7fffffff);
            }
        }
    }
}
