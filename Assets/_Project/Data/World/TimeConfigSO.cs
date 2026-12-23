using UnityEngine;

namespace Cuidacoches.Data.World
{
    [CreateAssetMenu(menuName = "Cuidacoches/World/Time Config", fileName = "TimeConfig")]
    public class TimeConfigSO : ScriptableObject
    {
        [Min(1f)] public float RealSecondsPerGameDay = 960f;
        public float MorningStartHour = 7f;
        public float AfternoonStartHour = 13f;
        public float NightStartHour = 20f;
        public float DayEndHour = 28f;
    }
}
