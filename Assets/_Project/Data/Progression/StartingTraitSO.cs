using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.Progression
{
    [CreateAssetMenu(menuName = "Cuidacoches/Progression/Starting Trait", fileName = "Trait_")]
    public class StartingTraitSO : ScriptableObject
    {
        public StartingTraitId TraitId = StartingTraitId.None;
        public string DisplayNameKey;
        public string DescriptionKey;
        public float AlcoholAddictionBonus = 0f;
        public float MaxHealthBonus = 0f;
        public float MeleeDamageMultiplier = 1f;
        public bool DisablesTent = false;
    }
}
