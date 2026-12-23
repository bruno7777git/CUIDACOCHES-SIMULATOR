using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Survival;

namespace Cuidacoches.Data.Economy
{
    [CreateAssetMenu(menuName = "Cuidacoches/Economy/Consumable Item", fileName = "Item_")]
    public class ConsumableItemSO : ItemSO
    {
        [Header("Vital Deltas")]
        public float HungerDelta;
        public float ThirstDelta;
        public float HealthDelta;
        public float EnergyDelta;
        public float BladderDelta;
        public float BowelDelta;
        [Range(0f, 1f)] public float FoodPoisonChance;

        [Header("Addiction & Effects")]
        public AddictionAxis AddictionAxis = AddictionAxis.None;
        [Min(0f)] public float AddictionSeverityGain = 0f;
        [Min(0f)] public float CravingRelief = 0f;
        public StatusEffectSO[] StatusEffectsToApply;
    }
}
