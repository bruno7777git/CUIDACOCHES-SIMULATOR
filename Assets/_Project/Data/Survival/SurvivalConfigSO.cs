using UnityEngine;

namespace Cuidacoches.Data.Survival
{
    [CreateAssetMenu(menuName = "Cuidacoches/Survival/Survival Config", fileName = "SurvivalConfig")]
    public class SurvivalConfigSO : ScriptableObject
    {
        [Header("Drain Rates (per real second)")]
        public float HungerDrainPerSec = 0.08f;
        public float ThirstDrainPerSec = 0.11f;
        public float EnergyDrainPerSec = 0.05f;
        public float BladderFillPerSec = 0.09f;
        public float BowelFillPerSec = 0.05f;
        public float StarvationHealthDrainPerSec = 0.6f;

        [Header("Permanent Initial Addiction Levels")]
        public float InitialNicotineAddiction = 1.0f;
        public float InitialAlcoholAddiction = 1.0f;
        public float InitialSubstancesAddiction = 0.0f;

        [Header("Craving Growth")]
        public float BaseCravingFillPerSec = 0.12f;
        public float WithdrawalThreshold = 70f;
    }
}
