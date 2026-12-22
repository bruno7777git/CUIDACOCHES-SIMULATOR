using UnityEngine;
using UnityEngine.Localization;

namespace Cuidacoches.Data.Parking
{
    [CreateAssetMenu(menuName = "Cuidacoches/Parking/Vehicle Archetype", fileName = "Vehicle_")]
    public class VehicleArchetypeSO : ScriptableObject
    {
        public string Id;
        public LocalizedString DisplayName;
        [Min(1f)] public float LengthMeters = 4.2f;
        [Min(1f)] public float WidthMeters = 1.8f;
        public GameObject Prefab;
        [Min(1)] public int BaseTipAmount = 25;
        [Min(0.1f)] public float BaseTipMultiplier = 1f;
        public bool IsVipCandidate;
        public bool HasAshtrayLoot = true;
    }
}
