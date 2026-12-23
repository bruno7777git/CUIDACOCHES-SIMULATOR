using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;

namespace Cuidacoches.Gameplay.World
{
    public sealed class WeatherState
    {
        private readonly WeatherProfileSO[] _profiles;

        public WeatherProfileSO Current { get; private set; }
        public WeatherType CurrentType => Current != null ? Current.WeatherType : WeatherType.Clear;

        public WeatherState(WeatherProfileSO[] profiles)
        {
            _profiles = profiles ?? new WeatherProfileSO[0];
            if (HasProfile(WeatherType.Clear)) SetWeather(WeatherType.Clear);
        }

        public bool HasProfile(WeatherType type)
        {
            return FindProfile(type) != null;
        }

        public WeatherProfileSO FindProfile(WeatherType type)
        {
            for (int i = 0; i < _profiles.Length; i++)
            {
                if (_profiles[i] != null && _profiles[i].WeatherType == type) return _profiles[i];
            }
            return null;
        }

        public void SetWeather(WeatherType type)
        {
            Current = FindProfile(type);
        }

        public static WeatherType SelectDailyWeather(int dayNumber, int seed)
        {
            unchecked
            {
                uint h = (uint)(dayNumber * 73856093) ^ (uint)(seed * 19349663);
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (WeatherType)(h % 5u);
            }
        }

        public float GetThirstMultiplier()
        {
            return Current != null ? Mathf.Max(0f, Current.ThirstDrainMult) : 1f;
        }

        /// <summary>Coat mitigates most of the extra cold/snow energy drain.</summary>
        public float GetEnergyDrainMultiplier(bool hasCoat)
        {
            float mult = Current != null ? Mathf.Max(0f, Current.EnergyDrainMult) : 1f;
            if (!hasCoat || Current == null) return mult;
            if (Current.WeatherType == WeatherType.Cold || Current.WeatherType == WeatherType.Snow)
            {
                return 1f + (mult - 1f) * 0.2f;
            }
            return mult;
        }

        public float GetBrakeDistanceMultiplier()
        {
            return Current != null ? Mathf.Max(0.1f, Current.CarBrakeDistanceMult) : 1f;
        }

        public float GetWindshieldDirtRate()
        {
            return Current != null ? Mathf.Max(0f, Current.WindshieldDirtRate) : 0f;
        }

        public float GetNpcVisionMultiplier()
        {
            return Current != null ? Mathf.Clamp(Current.NpcVisionMult, 0f, 2f) : 1f;
        }

        public float GetTipMultiplier()
        {
            return Current != null ? Mathf.Max(0f, Current.TipMultiplier) : 1f;
        }

        public bool ClearsPoopProps => CurrentType == WeatherType.Rain;
    }
}
