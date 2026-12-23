using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.Progression
{
    [CreateAssetMenu(menuName = "Cuidacoches/Progression/Skill Node", fileName = "Skill_")]
    public class SkillNodeSO : ScriptableObject
    {
        public string SkillId;
        public SkillBranch Branch = SkillBranch.LaburoYChamuyo;
        [Min(1)] public int RequiredLevel = 1;
        public string PrerequisiteSkillId = "";
        [Min(1)] public int CostPoints = 1;
        public string DisplayNameKey;
        public string DescriptionKey;

        [Header("Modifiers")]
        public float TipMultiplierBonus = 0f;
        public float MeleeDamageMultiplierBonus = 0f;
        public float MaxHealthBonus = 0f;
        public float MoveSpeedMultiplierBonus = 0f;
        [Range(0.1f, 2f)] public float StealthDetectionMultiplier = 1f;
        [Range(0f, 1f)] public float LossReductionBonus = 0f;
        public bool UnlocksAutoPark = false;
    }
}
