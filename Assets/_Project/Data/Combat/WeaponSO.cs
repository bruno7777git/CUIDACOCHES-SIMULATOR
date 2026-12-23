using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;

namespace Cuidacoches.Data.Combat
{
    [CreateAssetMenu(menuName = "Cuidacoches/Combat/Weapon", fileName = "Weapon_")]
    public class WeaponSO : ItemSO
    {
        [Min(0f)] public float DamageLight = 10f;
        [Min(0f)] public float DamageHeavy = 22f;
        [Min(0f)] public float StaminaCost = 10f;
        [Min(0.5f)] public float RangeMeters = 2.0f;
        [Tooltip("0 significa durabilidad infinita (ej. puños).")]
        [Min(0)] public int MaxDurability = 0;
        [Min(0f)] public float KnockbackForce = 3.5f;
        public bool StunsTargets = false;
        [Min(0f)] public float StunDurationSeconds = 0f;

        private void OnValidate()
        {
            Category = ItemCategory.Weapon;
        }
    }
}
