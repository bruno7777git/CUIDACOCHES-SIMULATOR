using UnityEngine;

namespace Cuidacoches.Gameplay.Crime
{
    public enum LockpickFeedbackType
    {
        None = 0,
        Hit = 1,
        Miss = 2
    }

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
        public const float MinRandomZoneCenter01 = 0.22f;
        public const float MaxRandomZoneCenter01 = 0.78f;

        public int PinsRequired { get; }
        public float GreenZoneWidth01 { get; }
        public float GreenZoneCenter01 { get; private set; }
        public float SpeedPerSec { get; }
        public float Pointer01 { get; private set; }
        public float PointerDirection { get; private set; } = 1f;
        public int PinsCompleted { get; private set; }
        public int Failures { get; private set; }
        public int AttemptsRemaining => Mathf.Max(0, MaxFailures - Failures);
        public bool IsCompleted => PinsCompleted >= PinsRequired;
        public bool IsFailed => Failures >= MaxFailures;
        public bool TriggeredAlarm { get; private set; }
        public LockpickFeedbackType LastStrikeFeedback { get; private set; } = LockpickFeedbackType.None;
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
            LastStrikeFeedback = LockpickFeedbackType.None;
        }

        public static float GetGreenZoneWidth(string neighborhoodId)
        {
            if (string.IsNullOrEmpty(neighborhoodId)) return UrbanGreenZoneWidth01;
            if (string.Equals(neighborhoodId, "ricos", System.StringComparison.OrdinalIgnoreCase)) return RichGreenZoneWidth01;
            return UrbanGreenZoneWidth01;
        }

        /// <summary>Fija el centro de la zona verde asegurando que no se salga de [0..1].</summary>
        public void SetGreenZoneCenter(float center01)
        {
            float half = GreenZoneWidth01 * 0.5f;
            GreenZoneCenter01 = Mathf.Clamp(center01, half, 1f - half);
        }

        /// <summary>
        /// Ubica la zona verde del proximo pin dentro de [0.22..0.78] (respetando el ancho para no desbordar).
        /// </summary>
        public void RandomizeNextPinZone(float roll01)
        {
            float half = GreenZoneWidth01 * 0.5f;
            float minCenter = Mathf.Max(MinRandomZoneCenter01, half);
            float maxCenter = Mathf.Min(MaxRandomZoneCenter01, 1f - half);
            if (maxCenter < minCenter)
            {
                GreenZoneCenter01 = 0.5f;
                return;
            }
            GreenZoneCenter01 = Mathf.Lerp(minCenter, maxCenter, Mathf.Clamp01(roll01));
        }

        /// <summary>
        /// Ubica la zona verde del proximo pin delante de la direccion actual del puntero
        /// (o invierte la direccion hacia el nuevo centro si no entra adelante), evitando esperas largas.
        /// </summary>
        public void RandomizeNextPinZoneAhead(float roll01)
        {
            const float minEdgeClearance = 0.10f;
            float half = GreenZoneWidth01 * 0.5f;
            float minCenter = Mathf.Max(MinRandomZoneCenter01, half);
            float maxCenter = Mathf.Min(MaxRandomZoneCenter01, 1f - half);
            if (maxCenter < minCenter)
            {
                GreenZoneCenter01 = 0.5f;
                return;
            }

            float clampedRoll = Mathf.Clamp01(roll01);
            float offset = half + minEdgeClearance;

            if (PointerDirection >= 0f)
            {
                float aheadMin = Pointer01 + offset;
                if (aheadMin <= maxCenter)
                {
                    GreenZoneCenter01 = Mathf.Lerp(Mathf.Max(aheadMin, minCenter), maxCenter, clampedRoll);
                    PointerDirection = 1f;
                    return;
                }

                float behindMax = Pointer01 - offset;
                if (behindMax >= minCenter)
                {
                    GreenZoneCenter01 = Mathf.Lerp(minCenter, Mathf.Min(behindMax, maxCenter), clampedRoll);
                    PointerDirection = -1f;
                    return;
                }
            }
            else
            {
                float aheadMax = Pointer01 - offset;
                if (aheadMax >= minCenter)
                {
                    GreenZoneCenter01 = Mathf.Lerp(minCenter, Mathf.Min(aheadMax, maxCenter), clampedRoll);
                    PointerDirection = -1f;
                    return;
                }

                float behindMin = Pointer01 + offset;
                if (behindMin <= maxCenter)
                {
                    GreenZoneCenter01 = Mathf.Lerp(Mathf.Max(behindMin, minCenter), maxCenter, clampedRoll);
                    PointerDirection = 1f;
                    return;
                }
            }

            RandomizeNextPinZone(clampedRoll);
            PointerDirection = Pointer01 <= GreenZoneCenter01 ? 1f : -1f;
        }

        /// <summary>
        /// Permite iniciar el puntero cerca de la accion en gameplay sin afectar el constructor determinista.
        /// </summary>
        public void StartFromPosition(float pointer01)
        {
            Pointer01 = Mathf.Clamp01(pointer01);
            PointerDirection = Pointer01 <= GreenZoneCenter01 ? 1f : -1f;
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
                LastStrikeFeedback = LockpickFeedbackType.Hit;
                return new LockpickStrikeResult(true, false, IsCompleted, false, TriggeredAlarm);
            }

            Failures++;
            LastStrikeFeedback = LockpickFeedbackType.Miss;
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
