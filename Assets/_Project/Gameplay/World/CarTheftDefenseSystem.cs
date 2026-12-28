using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.World
{
    public sealed class CarTheftDefenseSession
    {
        public string CarId { get; internal set; }
        public string ZoneId { get; internal set; }
        public float DurationSeconds { get; internal set; }
        public float ElapsedSeconds { get; internal set; }
        public bool IsActive { get; internal set; }
    }

    /// <summary>
    /// Schedules 10-14 s car theft attempts on cared cars and resolves them: player/worker
    /// interruptions award reputation/bonus, expiry penalizes the zone.
    /// </summary>
    public class CarTheftDefenseSystem : MonoBehaviour
    {
        private readonly Dictionary<string, CarTheftDefenseSession> _sessions = new Dictionary<string, CarTheftDefenseSession>();
        private readonly Dictionary<string, CarAIController> _cars = new Dictionary<string, CarAIController>();
        private readonly Dictionary<string, StreetZone> _zones = new Dictionary<string, StreetZone>();

        public int ActiveSessionCount
        {
            get
            {
                int count = 0;
                foreach (var kv in _sessions)
                {
                    if (kv.Value != null && kv.Value.IsActive) count++;
                }
                return count;
            }
        }

        public bool TryGetSession(string carId, out CarTheftDefenseSession session)
        {
            session = null;
            if (string.IsNullOrEmpty(carId)) return false;
            if (!_sessions.TryGetValue(carId, out var found) || found == null || !found.IsActive) return false;
            session = found;
            return true;
        }

        public bool StartTheftAttempt(CarAIController car, StreetZone zone, float durationSeconds)
        {
            if (car == null || zone == null) return false;
            string carId = car.CarId;
            if (_sessions.TryGetValue(carId, out var existing) && existing != null && existing.IsActive)
            {
                return true;
            }

            float duration = Mathf.Clamp(durationSeconds, 10f, 14f);
            var session = new CarTheftDefenseSession
            {
                CarId = carId,
                ZoneId = zone.ZoneId,
                DurationSeconds = duration,
                ElapsedSeconds = 0f,
                IsActive = true
            };
            _sessions[carId] = session;
            _cars[carId] = car;
            _zones[carId] = zone;
            car.IsUnderTheftAttack = true;
            EventBus.Publish(new CarTheftAttemptStartedEvent(carId, zone.ZoneId, car.transform.position, duration));
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            var ids = new List<string>(_sessions.Keys);
            for (int i = 0; i < ids.Count; i++)
            {
                if (!_sessions.TryGetValue(ids[i], out var session) || session == null || !session.IsActive) continue;
                session.ElapsedSeconds += deltaTime;
                if (session.ElapsedSeconds >= session.DurationSeconds)
                {
                    ResolveExpired(session);
                }
            }
        }

        public bool InterruptByPlayer(string carId, WalletSystem wallet)
        {
            if (string.IsNullOrEmpty(carId) || !_sessions.TryGetValue(carId, out var session) || session == null || !session.IsActive)
            {
                return false;
            }
            session.IsActive = false;
            var zone = GetZone(carId);
            CarAIController car = _cars.TryGetValue(carId, out var foundCar) ? foundCar : null;
            SetCarUnderAttack(carId, false);
            if (zone != null) zone.AddReputation(10f);
            int bonus = Mathf.Clamp(30 + Mathf.RoundToInt(session.DurationSeconds * 2f), 30, 80);
            if (car != null)
            {
                car.MarkDefendedByPlayer(bonus);
            }
            EventBus.Publish(new CarTheftAttemptResolvedEvent(session.CarId, session.ZoneId, true, false));
            RemoveSession(carId);
            return true;
        }

        public bool InterruptByWorker(string carId)
        {
            if (string.IsNullOrEmpty(carId) || !_sessions.TryGetValue(carId, out var session) || session == null || !session.IsActive)
            {
                return false;
            }
            session.IsActive = false;
            var zone = GetZone(carId);
            SetCarUnderAttack(carId, false);
            if (zone != null) zone.AddReputation(5f);
            EventBus.Publish(new CarTheftAttemptResolvedEvent(session.CarId, session.ZoneId, false, true));
            RemoveSession(carId);
            return true;
        }

        public bool IsLegitimateDefenseTarget(NpcBrain npc)
        {
            if (npc == null) return false;
            var thief = npc.GetComponent<CarThiefAI>();
            return thief != null && (thief.IsDefenseTarget || thief.IsActivelyRobbing);
        }

        /// <summary>Un empleado fisico de la cuadra intercepta el primer robo activo de su zona.</summary>
        public bool InterruptEarliestByWorkerInZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return false;
            string earliestCarId = null;
            float maxElapsed = float.MinValue;
            foreach (var kv in _sessions)
            {
                var session = kv.Value;
                if (session == null || !session.IsActive || session.ZoneId != zoneId) continue;
                if (session.ElapsedSeconds > maxElapsed)
                {
                    maxElapsed = session.ElapsedSeconds;
                    earliestCarId = kv.Key;
                }
            }
            return earliestCarId != null && InterruptByWorker(earliestCarId);
        }

        private void ResolveExpired(CarTheftDefenseSession session)
        {
            session.IsActive = false;
            if (_cars.TryGetValue(session.CarId, out var car) && car != null)
            {
                car.MarkTheftSucceeded();
            }
            SetCarUnderAttack(session.CarId, false);
            var zone = GetZone(session.CarId);
            if (zone != null) zone.AddReputation(-15f);
            EventBus.Publish(new CarTheftAttemptResolvedEvent(session.CarId, session.ZoneId, false, false));
            RemoveSession(session.CarId);
        }

        private StreetZone GetZone(string carId)
        {
            return _zones.TryGetValue(carId, out var zone) ? zone : null;
        }

        private void SetCarUnderAttack(string carId, bool underAttack)
        {
            if (_cars.TryGetValue(carId, out var car) && car != null)
            {
                car.IsUnderTheftAttack = underAttack;
            }
        }

        private void RemoveSession(string carId)
        {
            _sessions.Remove(carId);
            _cars.Remove(carId);
            _zones.Remove(carId);
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }
    }
}
