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

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class StartingTraitApplier
    {
        private static readonly System.Collections.Generic.HashSet<int> AppliedRuntimeIds = new System.Collections.Generic.HashSet<int>();

        public static float AppliedMeleeMultiplier { get; private set; } = 1f;
        public static float AppliedMaxHealthBonus { get; private set; } = 0f;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AppliedRuntimeIds.Clear();
            AppliedMeleeMultiplier = 1f;
            AppliedMaxHealthBonus = 0f;
        }

        /// <summary>Limpia los estaticos del rasgo para arrancar una partida nueva sin heredar bonificaciones.</summary>
        public static void ResetForNewGame()
        {
            AppliedRuntimeIds.Clear();
            AppliedMeleeMultiplier = 1f;
            AppliedMaxHealthBonus = 0f;
        }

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
            AppliedMaxHealthBonus = effects.MaxHealthBonus;
            bool shouldApplyStats = runtime != null && AppliedRuntimeIds.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(runtime));
            if (shouldApplyStats && runtime.Addiction != null && effects.AlcoholAddictionBonus > 0f)
            {
                float alcohol = runtime.Addiction.GetLevel(AddictionAxis.Alcohol) + effects.AlcoholAddictionBonus;
                runtime.Addiction.SetRaw(AddictionAxis.Alcohol, alcohol, runtime.Addiction.GetCraving(AddictionAxis.Alcohol));
            }
            if (shouldApplyStats && runtime.Survival != null && effects.MaxHealthBonus > 0f)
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
