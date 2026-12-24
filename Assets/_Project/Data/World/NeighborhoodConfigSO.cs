using UnityEngine;
using UnityEngine.Localization;

namespace Cuidacoches.Data.World
{
    /// <summary>
    /// Per-neighborhood simulation profile: economy/traffic multipliers, theft risk,
    /// police presence and special rules (stadium match days, always-open clubs).
    /// </summary>
    [CreateAssetMenu(menuName = "Cuidacoches/World/Neighborhood Config", fileName = "Neighborhood_")]
    public class NeighborhoodConfigSO : ScriptableObject
    {
        public string NeighborhoodId = "urbano";
        public LocalizedString DisplayName;
        [Min(0f)] public float TrafficMultiplier = 1f;
        [Min(0f)] public float TipMultiplier = 1f;
        [Min(0f)] public float CarThiefRiskPerMinute = 0.2f;
        [Min(0f)] public float PolicePresenceMultiplier = 1f;
        public bool HasAlwaysOpenClubs;
        public bool HasStadium;
        [Min(0f)] public float StadiumMatchDayTrafficMultiplier = 2.6f;
        [Min(0f)] public float StadiumMatchDayTipMultiplier = 1.5f;
    }
}
