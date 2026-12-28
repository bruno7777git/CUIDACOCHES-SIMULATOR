using System;
using Cuidacoches.Data.Survival;

namespace Cuidacoches.Gameplay.Survival
{
    public sealed class SurvivalState
    {
        private readonly SurvivalConfigSO _config;

        public float MaxHealth { get; set; } = 100f;
        public float Health { get; set; } = 100f;
        public float Stamina { get; set; } = 100f;
        public float Energy { get; set; } = 100f;
        public float Hunger { get; set; } = 100f;
        public float Thirst { get; set; } = 100f;
        public float Bladder { get; set; } = 0f;
        public float Bowel { get; set; } = 0f;

        public SurvivalState(SurvivalConfigSO config)
        {
            _config = config;
        }

        public const float BaseStaminaRegenPerSec = 14f;
        public const float LowEnergyStaminaRegenPerSec = 6f;

        public void Tick(float deltaTime, float thirstMult, out bool bladderAccident, out bool bowelAccident, float energyMult = 1f)
        {
            bladderAccident = false;
            bowelAccident = false;
            if (deltaTime <= 0f || _config == null) return;

            Hunger = Clamp100(Hunger - _config.HungerDrainPerSec * deltaTime);
            Thirst = Clamp100(Thirst - _config.ThirstDrainPerSec * Math.Max(0.2f, thirstMult) * deltaTime);
            Energy = Clamp100(Energy - _config.EnergyDrainPerSec * Math.Max(0.05f, energyMult) * deltaTime);
            Bladder = Clamp100(Bladder + _config.BladderFillPerSec * deltaTime);
            Bowel = Clamp100(Bowel + _config.BowelFillPerSec * deltaTime);

            float staminaRegen = Energy < 20f ? LowEnergyStaminaRegenPerSec : BaseStaminaRegenPerSec;
            Stamina = Clamp100(Stamina + staminaRegen * deltaTime);

            if (Hunger <= 0f || Thirst <= 0f)
            {
                Health = ClampHealth(Health - _config.StarvationHealthDrainPerSec * deltaTime);
            }

            if (Bladder >= 100f)
            {
                Bladder = 0f;
                bladderAccident = true;
            }
            if (Bowel >= 100f)
            {
                Bowel = 0f;
                bowelAccident = true;
            }
        }

        public void ApplyDeltas(float hunger, float thirst, float health, float energy, float bladder, float bowel)
        {
            Hunger = Clamp100(Hunger + hunger);
            Thirst = Clamp100(Thirst + thirst);
            Health = ClampHealth(Health + health);
            Energy = Clamp100(Energy + energy);
            Bladder = Clamp100(Bladder + bladder);
            Bowel = Clamp100(Bowel + bowel);
        }

        public void Sleep(float energyTarget)
        {
            Energy = Math.Max(Energy, Clamp100(energyTarget));
            Stamina = 100f;
            // Dormir recupera hambre y sed hasta un piso razonable (E12), sin bajar lo que ya estaba mejor.
            Hunger = Clamp100(Math.Max(Hunger, 55f));
            Thirst = Clamp100(Math.Max(Thirst, 55f));
            Bladder = Math.Min(Bladder, 85f);
            Bowel = Math.Min(Bowel, 85f);
        }

        private float ClampHealth(float v) => Math.Max(0f, Math.Min(Math.Max(1f, MaxHealth), v));
        private static float Clamp100(float v) => Math.Max(0f, Math.Min(100f, v));
    }
}
