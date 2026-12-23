using UnityEngine;

namespace Cuidacoches.Gameplay.Combat
{
    public sealed class DamageableState
    {
        public float MaxHealth { get; }
        public float Health { get; private set; }
        public float StunRemaining { get; private set; }
        public bool IsKnockedOut => Health <= 0f;
        public bool IsStunned => StunRemaining > 0f;

        public DamageableState(float maxHealth)
        {
            MaxHealth = Mathf.Max(1f, maxHealth);
            Health = MaxHealth;
        }

        public bool ApplyDamage(float rawAmount, bool isBlocking, out float appliedDamage)
        {
            appliedDamage = 0f;
            if (IsKnockedOut || rawAmount <= 0f) return false;

            float mult = isBlocking ? 0.30f : 1.0f; // Bloqueo reduce daño un 70%
            appliedDamage = rawAmount * mult;
            Health = Mathf.Max(0f, Health - appliedDamage);
            return IsKnockedOut;
        }

        public void ApplyStun(float seconds)
        {
            if (seconds > StunRemaining)
            {
                StunRemaining = seconds;
            }
        }

        public void Tick(float deltaTime)
        {
            if (StunRemaining > 0f)
            {
                StunRemaining = Mathf.Max(0f, StunRemaining - Mathf.Max(0f, deltaTime));
            }
        }

        public void ResetHealth(float ratio01 = 1f)
        {
            Health = MaxHealth * Mathf.Clamp01(ratio01);
            StunRemaining = 0f;
        }
    }
}
