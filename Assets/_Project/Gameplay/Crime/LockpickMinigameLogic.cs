using UnityEngine;

namespace Cuidacoches.Gameplay.Crime
{
    public readonly struct LockpickStrikeResult
    {
        public readonly bool Success;
        public readonly bool Missed;
        public readonly bool Completed;
        public readonly bool Failed;
        public readonly bool TriggeredAlarm;

        public LockpickStrikeResult(bool success, bool missed, bool completed, bool failed, bool triggeredAlarm)
        {
            Success = success;
            Missed = missed;
            Completed = completed;
            Failed = failed;
            TriggeredAlarm = triggeredAlarm;
        }
    }

    /// <summary>
    /// Logica pura del minijuego de ganzua: puntero rebotando, zona verde y 2 fallos que
    /// rompen la ganzua con chance de disparar la alarma del auto.
    /// </summary>
    public sealed class LockpickMinigameLogic
    {
        public const int MaxFailures = 2;
        public const int DefaultPinsRequired = 2;
        public const float DefaultSpeedPerSec = 0.9f;
        public const float UrbanGreenZoneWidth01 = 0.32f;
        public const float RichGreenZoneWidth01 = 0.18f;

        public int PinsRequired { get; }
        public float GreenZoneWidth01 { get; }
        public float GreenZoneCenter01 { get; }
        public float SpeedPerSec { get; }
        public float Pointer01 { get; private set; }
        public float PointerDirection { get; private set; } = 1f;
        public int PinsCompleted { get; private set; }
        public int Failures { get; private set; }
        public bool IsCompleted => PinsCompleted >= PinsRequired;
        public bool IsFailed => Failures >= MaxFailures;
        public bool TriggeredAlarm { get; private set; }
        public float AlarmChance { get; set; } = 0.35f;
        public float AlarmRollOverride { get; set; } = -1f;
        public bool PointerInGreenZone => Mathf.Abs(Pointer01 - GreenZoneCenter01) <= GreenZoneWidth01 * 0.5f;

        public LockpickMinigameLogic(int pinsRequired, float greenZoneWidth01, float speedPerSec)
        {
            PinsRequired = Mathf.Max(1, pinsRequired);
            GreenZoneWidth01 = Mathf.Clamp(greenZoneWidth01, 0.05f, 0.9f);
            SpeedPerSec = Mathf.Max(0.05f, speedPerSec);
            GreenZoneCenter01 = 0.5f;
            Pointer01 = 0f;
            PointerDirection = 1f;
        }

        public static float GetGreenZoneWidth(string neighborhoodId)
        {
            if (string.IsNullOrEmpty(neighborhoodId)) return UrbanGreenZoneWidth01;
            if (string.Equals(neighborhoodId, "ricos", System.StringComparison.OrdinalIgnoreCase)) return RichGreenZoneWidth01;
            return UrbanGreenZoneWidth01;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || IsCompleted || IsFailed) return;
            float p = Pointer01 + PointerDirection * SpeedPerSec * deltaTime;
            while (p > 1f || p < 0f)
            {
                if (p > 1f)
                {
                    p = 2f - p;
                    PointerDirection = -1f;
                }
                else if (p < 0f)
                {
                    p = -p;
                    PointerDirection = 1f;
                }
            }
            Pointer01 = Mathf.Clamp01(p);
        }

        public LockpickStrikeResult TryStrikePin()
        {
            if (IsCompleted || IsFailed)
            {
                return new LockpickStrikeResult(false, false, IsCompleted, IsFailed, TriggeredAlarm);
            }

            if (PointerInGreenZone)
            {
                PinsCompleted++;
                return new LockpickStrikeResult(true, false, IsCompleted, false, TriggeredAlarm);
            }

            Failures++;
            bool failed = IsFailed;
            bool alarm = false;
            if (failed)
            {
                float roll = AlarmRollOverride >= 0f ? AlarmRollOverride : Random.value;
                alarm = roll < AlarmChance;
                TriggeredAlarm = alarm;
            }
            return new LockpickStrikeResult(false, true, false, failed, alarm);
        }
    }
}
