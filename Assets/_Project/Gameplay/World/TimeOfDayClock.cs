using System;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;

namespace Cuidacoches.Gameplay.World
{
    public sealed class TimeOfDayClock
    {
        private readonly float _realSecondsPerDay;
        private readonly float _morningStart;
        private readonly float _afternoonStart;
        private readonly float _nightStart;
        private readonly float _dayEnd;

        public float CurrentHour { get; private set; }
        public int DayNumber { get; private set; } = 1;
        public bool DayEndedThisTick { get; private set; }
        public float HoursPerRealSecond => (_dayEnd - _morningStart) / Mathf.Max(1f, _realSecondsPerDay);
        public TimeBlock CurrentBlock => GetBlockForHour(CurrentHour);

        public TimeOfDayClock(TimeConfigSO config = null)
        {
            _realSecondsPerDay = config != null ? config.RealSecondsPerGameDay : 960f;
            _morningStart = config != null ? config.MorningStartHour : 7f;
            _afternoonStart = config != null ? config.AfternoonStartHour : 13f;
            _nightStart = config != null ? config.NightStartHour : 20f;
            _dayEnd = config != null ? config.DayEndHour : 28f;
            if (_dayEnd <= _morningStart) _dayEnd = _morningStart + 21f;
            if (_afternoonStart <= _morningStart) _afternoonStart = _morningStart + 6f;
            if (_nightStart <= _afternoonStart) _nightStart = _afternoonStart + 7f;
            if (_nightStart >= _dayEnd) _nightStart = _dayEnd - 1f;
            CurrentHour = _morningStart;
        }

        /// <summary>Advances the clock by real seconds and returns true when the time block changed.</summary>
        public bool Tick(float deltaTime)
        {
            DayEndedThisTick = false;
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return false;

            TimeBlock previous = CurrentBlock;
            double advance = (double)deltaTime * HoursPerRealSecond;
            double span = _dayEnd - _morningStart;
            double relative = (CurrentHour - _morningStart) + advance;
            if (relative < 0d) relative = 0d;

            int daysPassed = (int)Math.Floor(relative / span);
            relative -= daysPassed * span;
            if (daysPassed > 0)
            {
                DayNumber += daysPassed;
                DayEndedThisTick = true;
            }

            CurrentHour = _morningStart + (float)relative;
            if (CurrentHour >= _dayEnd || float.IsNaN(CurrentHour))
            {
                CurrentHour = _morningStart;
                DayNumber++;
                DayEndedThisTick = true;
            }
            return CurrentBlock != previous;
        }

        public TimeBlock GetBlockForHour(float hour)
        {
            if (hour < _morningStart) return TimeBlock.Night;
            if (hour < _afternoonStart) return TimeBlock.Morning;
            if (hour < _nightStart) return TimeBlock.Afternoon;
            return TimeBlock.Night;
        }

        public void AdvanceToNextMorning()
        {
            DayNumber++;
            CurrentHour = _morningStart;
            DayEndedThisTick = false;
        }

        /// <summary>Avanza el reloj horas exactas (usado por salidas de la carcel).</summary>
        public void AdvanceHours(float hours)
        {
            if (hours <= 0f || float.IsNaN(hours) || float.IsInfinity(hours)) return;
            double span = _dayEnd - _morningStart;
            double relative = (CurrentHour - _morningStart) + hours;
            int daysPassed = (int)Math.Floor(relative / span);
            relative -= daysPassed * span;
            if (daysPassed > 0)
            {
                DayNumber += daysPassed;
                DayEndedThisTick = true;
            }
            CurrentHour = _morningStart + (float)relative;
            if (CurrentHour >= _dayEnd)
            {
                CurrentHour = _morningStart;
                DayNumber++;
                DayEndedThisTick = true;
            }
        }

        public void SyncToMorning(int dayNumber)
        {
            if (dayNumber > 0) DayNumber = dayNumber;
            CurrentHour = _morningStart;
            DayEndedThisTick = false;
        }

        public void SetTime(int dayNumber, float hour)
        {
            DayNumber = Math.Max(1, dayNumber);
            float span = _dayEnd - _morningStart;
            if (float.IsNaN(hour) || float.IsInfinity(hour)) hour = _morningStart;
            if (hour >= 0f && hour < _morningStart) hour += 24f;
            float relative = (hour - _morningStart) % span;
            if (relative < 0f) relative += span;
            CurrentHour = _morningStart + relative;
            // An exact wrap to DayEnd is normalized to the same instant of the next morning.
            if (CurrentHour >= _dayEnd) CurrentHour = _morningStart;
        }
    }
}
