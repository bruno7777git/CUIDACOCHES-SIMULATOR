using UnityEngine;
using Cuidacoches.Data.Combat;

namespace Cuidacoches.Gameplay.Combat
{
    public readonly struct MeleeHitResult
    {
        public readonly float Damage;
        public readonly float Knockback;
        public readonly int NextDurability;
        public readonly bool WeaponBroken;
        public readonly float StunSeconds;

        public MeleeHitResult(float damage, float knockback, int nextDurability, bool weaponBroken, float stunSeconds)
        {
            Damage = damage;
            Knockback = knockback;
            NextDurability = nextDurability;
            WeaponBroken = weaponBroken;
            StunSeconds = stunSeconds;
        }
    }

    public static class MeleeCombatLogic
    {
        public const float BlockDamageMultiplier = 0.30f; // 70% reducción
        public const float HeavyBlockPierceMultiplier = 0.55f;

        public static MeleeHitResult ComputeHit(WeaponSO weapon, bool isHeavy, bool targetBlocking, int currentDurability)
        {
            float baseDamage = weapon != null
                ? (isHeavy ? weapon.DamageHeavy : weapon.DamageLight)
                : (isHeavy ? 18f : 8f);
            float knockback = weapon != null ? weapon.KnockbackForce : 3f;
            if (isHeavy) knockback *= 1.45f;

            float finalDamage = baseDamage;
            if (targetBlocking)
            {
                finalDamage *= isHeavy ? HeavyBlockPierceMultiplier : BlockDamageMultiplier;
            }

            float stun = 0f;
            if (weapon != null && weapon.StunsTargets)
            {
                finalDamage = 0f;
                stun = weapon.StunDurationSeconds > 0f ? weapon.StunDurationSeconds : 5f;
            }

            int nextDur = currentDurability;
            bool broken = false;
            if (weapon != null && weapon.MaxDurability > 0)
            {
                nextDur = Mathf.Max(0, currentDurability - 1);
                broken = nextDur == 0;
            }

            return new MeleeHitResult(finalDamage, knockback, nextDur, broken, stun);
        }
    }
}
