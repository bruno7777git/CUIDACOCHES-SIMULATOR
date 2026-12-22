using UnityEngine;
using UnityEngine.Localization;

namespace Cuidacoches.Data.Parking
{
    [CreateAssetMenu(menuName = "Cuidacoches/Parking/Driver Profile", fileName = "Driver_")]
    public class DriverProfileSO : ScriptableObject
    {
        public string Id;
        public LocalizedString ArchetypeName;
        [Min(0.5f)] public float ReverseSpeed = 2.2f;
        [Min(0f)] public float BrakeDelaySeconds = 0.15f;
        [Min(3f)] public float PatienceSeconds = 18f;
        [Min(0.1f)] public float TipMultiplier = 1f;
        [Range(0f, 1f)] public float RefusePayChance = 0.05f;
        [Range(0f, 1f)] public float InsultChance = 0.1f;
        [Range(0f, 1f)] public float ValetOfferChance = 0.1f;
        public bool SpontaneousPauseEnabled;
        [Min(0.5f)] public float PauseIntervalSeconds = 2f;
        [Min(0f)] public float SpeedSurgeVariance = 0f;
        public string[] BarkKeys;
    }
}
