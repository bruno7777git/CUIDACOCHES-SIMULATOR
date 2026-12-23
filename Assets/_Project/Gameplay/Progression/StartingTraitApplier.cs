using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Progression
{
    public struct StartingTraitEffects
    {
        public float AlcoholAddictionBonus;
        public float MaxHealthBonus;
        public float MeleeDamageMultiplier;
        public bool DisablesTent;
    }

    public static class StartingTraitApplier
    {
        public static float AppliedMeleeMultiplier { get; private set; } = 1f;

        public static StartingTraitEffects GetEffects(StartingTraitId traitId)
        {
            switch (traitId)
            {
                case StartingTraitId.FunctionalAlcoholic:
                    return new StartingTraitEffects
                    {
                        AlcoholAddictionBonus = 0.5f,
                        MaxHealthBonus = 0f,
                        MeleeDamageMultiplier = 1f,
                        DisablesTent = false
                    };
                case StartingTraitId.ExBoxer:
                    return new StartingTraitEffects
                    {
                        AlcoholAddictionBonus = 0f,
                        MaxHealthBonus = 20f,
                        MeleeDamageMultiplier = 1.25f,
                        DisablesTent = false
                    };
                case StartingTraitId.NoTentHardMode:
                    return new StartingTraitEffects
                    {
                        AlcoholAddictionBonus = 0f,
                        MaxHealthBonus = 0f,
                        MeleeDamageMultiplier = 1f,
                        DisablesTent = true
                    };
                default:
                    return new StartingTraitEffects
                    {
                        AlcoholAddictionBonus = 0f,
                        MaxHealthBonus = 0f,
                        MeleeDamageMultiplier = 1f,
                        DisablesTent = false
                    };
            }
        }

        public static StartingTraitEffects Apply(
            StartingTraitId traitId,
            SurvivalRuntime runtime,
            SleepSpotInteractable tent,
            SleepSpotInteractable cardboard)
        {
            var effects = GetEffects(traitId);
            AppliedMeleeMultiplier = effects.MeleeDamageMultiplier;
            if (runtime != null && runtime.Addiction != null && effects.AlcoholAddictionBonus > 0f)
            {
                float alcohol = runtime.Addiction.GetLevel(AddictionAxis.Alcohol) + effects.AlcoholAddictionBonus;
                runtime.Addiction.SetRaw(AddictionAxis.Alcohol, alcohol, runtime.Addiction.GetCraving(AddictionAxis.Alcohol));
            }
            if (runtime != null && runtime.Survival != null && effects.MaxHealthBonus > 0f)
            {
                runtime.Survival.MaxHealth += effects.MaxHealthBonus;
                runtime.Survival.Health += effects.MaxHealthBonus;
            }
            if (tent != null && effects.DisablesTent)
            {
                tent.SetTentState(TentState.None);
            }
            return effects;
        }
    }
}
