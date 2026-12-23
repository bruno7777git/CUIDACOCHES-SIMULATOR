using UnityEngine;
using UnityEngine.Localization;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.World
{
    [CreateAssetMenu(menuName = "Cuidacoches/World/City Event", fileName = "Event_")]
    public class CityEventSO : ScriptableObject
    {
        public string EventId;
        public LocalizedString DisplayName;
        public CityEventKind EventKind = CityEventKind.Scheduled;
        public string TargetZoneId;
        public TimeBlock[] ValidTimeBlocks;
        [Min(0f)] public float TrafficMultiplier = 1f;
        [Min(0f)] public float TipMultiplier = 1f;
        [Min(0f)] public float ValetChanceBonus = 0f;
        [Min(0.1f)] public float DurationGameHours = 2f;
    }
}
