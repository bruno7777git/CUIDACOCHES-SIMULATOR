using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.Progression
{
    [CreateAssetMenu(menuName = "Cuidacoches/Progression/Milestone", fileName = "Milestone_")]
    public class MilestoneSO : ScriptableObject
    {
        public string MilestoneId;
        public string TitleKey;
        [Min(1)] public int TargetValue = 1;
        public StartingTraitId UnlocksTrait = StartingTraitId.None;
    }
}
