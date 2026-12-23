using UnityEngine;
using UnityEngine.Localization;

namespace Cuidacoches.Data.Survival
{
    [CreateAssetMenu(menuName = "Cuidacoches/Survival/Status Effect", fileName = "StatusEffect_")]
    public class StatusEffectSO : ScriptableObject
    {
        public string Id;
        public LocalizedString DisplayName;
        [Min(1f)] public float DurationSeconds = 60f;
        public bool IsPositive = true;
        public bool IsHangover;
        public bool IsSmellDebuff;
        public float MoveSpeedMult = 1f;
        public float MeleeDamageMult = 1f;
        public float ColdResist = 0f;
        public float ThirstDrainMult = 1f;
        public float ParkingShakeAmount = 0f;
        public StatusEffectSO AftermathEffect;
    }
}
