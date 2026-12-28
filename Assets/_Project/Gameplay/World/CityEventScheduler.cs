using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;

namespace Cuidacoches.Gameplay.World
{
    public sealed class ActiveCityEvent
    {
        public CityEventSO Definition;
        public float RemainingGameHours;
    }

    public sealed class CityEventScheduler
    {
        private readonly CityEventSO[] _catalog;
        private readonly List<ActiveCityEvent> _active = new List<ActiveCityEvent>();

        public IReadOnlyList<ActiveCityEvent> ActiveEvents => _active;

        public float TrafficMultiplier
        {
            get
            {
                float mult = 1f;
                for (int i = 0; i < _active.Count; i++)
                {
                    mult *= Mathf.Max(0f, _active[i].Definition.TrafficMultiplier);
                }
                return mult;
            }
        }

        public float TipMultiplier
        {
            get
            {
                float mult = 1f;
                for (int i = 0; i < _active.Count; i++)
                {
                    mult *= Mathf.Max(0f, _active[i].Definition.TipMultiplier);
                }
                return mult;
            }
        }

        public float ValetChanceBonus
        {
            get
            {
                float bonus = 0f;
                for (int i = 0; i < _active.Count; i++)
                {
                    bonus += Mathf.Max(0f, _active[i].Definition.ValetChanceBonus);
                }
                return bonus;
            }
        }

        public CityEventScheduler(CityEventSO[] catalog)
        {
            _catalog = catalog ?? new CityEventSO[0];
        }

        public CityEventSO FindEvent(string eventId)
        {
            for (int i = 0; i < _catalog.Length; i++)
            {
                if (_catalog[i] != null && _catalog[i].EventId == eventId) return _catalog[i];
            }
            return null;
        }

        public CityEventSO FindActive(string eventId)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Definition != null && _active[i].Definition.EventId == eventId) return _active[i].Definition;
            }
            return null;
        }

        public bool IsValidForBlock(CityEventSO evt, TimeBlock block)
        {
            if (evt == null || evt.ValidTimeBlocks == null) return false;
            for (int i = 0; i < evt.ValidTimeBlocks.Length; i++)
            {
                if (evt.ValidTimeBlocks[i] == block) return true;
            }
            return false;
        }

        public CityEventSO TryActivate(string eventId, TimeBlock currentBlock)
        {
            var evt = FindEvent(eventId);
            if (evt == null || !IsValidForBlock(evt, currentBlock)) return null;
            if (FindActive(eventId) != null) return null;

            _active.Add(new ActiveCityEvent
            {
                Definition = evt,
                RemainingGameHours = Mathf.Max(0.1f, evt.DurationGameHours)
            });
            return evt;
        }

        public CityEventSO TryStartStoreRobbery(TimeBlock currentBlock)
        {
            return TryActivate("event_store_robbery", currentBlock);
        }

        public CityEventSO TryStartPoliceRaid(TimeBlock currentBlock, bool hasRecentCrimes)
        {
            if (!hasRecentCrimes) return null;
            return TryActivate("event_police_raid", currentBlock);
        }

        public int Tick(float deltaGameHours, List<CityEventSO> endedOut = null)
        {
            if (deltaGameHours <= 0f || float.IsNaN(deltaGameHours)) return 0;
            int endedCount = 0;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                _active[i].RemainingGameHours -= deltaGameHours;
                if (_active[i].RemainingGameHours <= 0f)
                {
                    var def = _active[i].Definition;
                    _active.RemoveAt(i);
                    endedCount++;
                    if (endedOut != null && def != null) endedOut.Add(def);
                }
            }
            return endedCount;
        }

        public bool Cancel(string eventId)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i].Definition != null && _active[i].Definition.EventId == eventId)
                {
                    _active.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Restaura un evento activo guardado sin publicar eventos ni consumir tiempo.</summary>
        public bool RestoreActive(string eventId, float remainingGameHours)
        {
            var evt = FindEvent(eventId);
            if (evt == null || FindActive(eventId) != null) return false;
            if (float.IsNaN(remainingGameHours) || float.IsInfinity(remainingGameHours) || remainingGameHours <= 0f)
            {
                remainingGameHours = evt.DurationGameHours;
            }
            _active.Add(new ActiveCityEvent
            {
                Definition = evt,
                RemainingGameHours = Mathf.Max(0.1f, remainingGameHours)
            });
            return true;
        }

        public void ClearActive()
        {
            _active.Clear();
        }
    }
}
