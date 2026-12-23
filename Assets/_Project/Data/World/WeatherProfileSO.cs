using UnityEngine;
using UnityEngine.Localization;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.World
{
    [CreateAssetMenu(menuName = "Cuidacoches/World/Weather Profile", fileName = "Weather_")]
    public class WeatherProfileSO : ScriptableObject
    {
        public WeatherType WeatherType = WeatherType.Clear;
        public LocalizedString DisplayName;
        [Min(0f)] public float ThirstDrainMult = 1f;
        [Min(0f)] public float EnergyDrainMult = 1f;
        [Min(0.1f)] public float CarBrakeDistanceMult = 1f;
        [Min(0f)] public float WindshieldDirtRate = 0f;
        [Range(0f, 2f)] public float NpcVisionMult = 1f;
        [Min(0f)] public float TipMultiplier = 1f;
    }
}
