using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.Crime
{
    [CreateAssetMenu(menuName = "Cuidacoches/Crime/CrimeDefinition", fileName = "Crime_")]
    public class CrimeDefinitionSO : ScriptableObject
    {
        public CrimeType CrimeType = CrimeType.Vandalism;
        public CrimeSeverity Severity = CrimeSeverity.Low;
        [Min(0)] public int FineAmount = 25;
        public bool ConfiscatesContraband = true;
        public bool SpawnsPoliceReinforcements = false;
        [Range(0f, 1f)] public float WitnessAlertChance = 0.6f;
        [Min(5f)] public float PolicePursuitDuration = 25f;
    }
}
