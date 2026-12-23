using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Survival
{
    public class SurvivalAndAddictionTests
    {
        [Test]
        public void SurvivalState_DrainsVitals_AndTriggersBladderOrBowelAccidentAt100()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            cfg.HungerDrainPerSec = 1f;
            cfg.ThirstDrainPerSec = 2f;
            cfg.EnergyDrainPerSec = 0.5f;
            cfg.BladderFillPerSec = 10f;
            cfg.BowelFillPerSec = 10f;
            try
            {
                var state = new SurvivalState(cfg);
                state.Tick(5f, thirstMult: 1f, out bool bladderAcc, out bool bowelAcc);
                Assert.AreEqual(95f, state.Hunger, 0.01f);
                Assert.AreEqual(90f, state.Thirst, 0.01f);
                Assert.IsFalse(bladderAcc);
                Assert.IsFalse(bowelAcc);

                // Push bladder past 100 -> triggers accident and resets bladder
                state.Tick(6f, thirstMult: 1f, out bladderAcc, out bowelAcc);
                Assert.IsTrue(bladderAcc);
                Assert.AreEqual(0f, state.Bladder, 0.01f);

                // Push bowel to 100
                state.ApplyDeltas(0f, 0f, 0f, 0f, 0f, 100f);
                state.Tick(0.1f, 1f, out _, out bowelAcc);
                Assert.IsTrue(bowelAcc);
                Assert.AreEqual(0f, state.Bowel, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void AddictionState_StartsAddicted_NeverDecays_AndScalesWithEveryUse()
        {
            var addiction = new AddictionState(initialNicotine: 1.0f, initialAlcohol: 1.0f, initialSubstances: 0.0f);

            // Waiting long time raises craving & triggers withdrawal, NEVER cures AddictionLevel (Review Focus #1)
            addiction.Tick(1000f, baseCravingFillPerSec: 0.5f, withdrawalThreshold: 70f);
            Assert.IsTrue(addiction.IsInWithdrawal(70f));
            Assert.AreEqual(1.0f, addiction.GetLevel(AddictionAxis.Nicotine), 0.001f);
            Assert.AreEqual(1.0f, addiction.GetLevel(AddictionAxis.Alcohol), 0.001f);

            // Smoking a cig butt calms craving temporarily AND permanently raises AddictionLevel
            addiction.Consume(AddictionAxis.Nicotine, severityGain: 0.08f, cravingRelief: 50f);
            Assert.Greater(addiction.GetLevel(AddictionAxis.Nicotine), 1.07f);
            Assert.Less(addiction.GetCraving(AddictionAxis.Nicotine), 100f);

            // First substance use permanently activates Substances axis
            addiction.Consume(AddictionAxis.Substances, severityGain: 0.45f, cravingRelief: 95f);
            Assert.AreEqual(0.45f, addiction.GetLevel(AddictionAxis.Substances), 0.001f);
        }

        [Test]
        public void StatusEffectRunner_AppliesAftermathHangoverAutomaticallyOnExpiry()
        {
            var hangover = ScriptableObject.CreateInstance<StatusEffectSO>();
            hangover.Id = "hangover"; hangover.DurationSeconds = 50f; hangover.IsPositive = false; hangover.IsHangover = true; hangover.ThirstDrainMult = 1.8f;

            var drunk = ScriptableObject.CreateInstance<StatusEffectSO>();
            drunk.Id = "drunk"; drunk.DurationSeconds = 10f; drunk.IsPositive = true; drunk.MeleeDamageMult = 1.35f; drunk.AftermathEffect = hangover;

            try
            {
                var runner = new StatusEffectRunner();
                runner.Apply(drunk);
                Assert.AreEqual(1.35f, runner.MeleeDamageMultiplier, 0.001f);
                Assert.IsFalse(runner.HasHangover);

                // Expire drunk -> hangover activates automatically
                runner.Tick(11f);
                Assert.IsTrue(runner.HasHangover);
                Assert.AreEqual(1.8f, runner.ThirstDrainMultiplier, 0.001f);
                Assert.AreEqual(1.0f, runner.MeleeDamageMultiplier, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(drunk);
                Object.DestroyImmediate(hangover);
            }
        }
    }
}
