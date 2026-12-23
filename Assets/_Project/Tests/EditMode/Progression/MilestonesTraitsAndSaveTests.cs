using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Progression
{
    public class MilestonesTraitsAndSaveTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _tempDir = Path.Combine(Path.GetTempPath(), "cuidacoches_hito6_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        private static MilestoneSO MakeMilestone(string id, int target, StartingTraitId trait)
        {
            var m = ScriptableObject.CreateInstance<MilestoneSO>();
            m.MilestoneId = id;
            m.TitleKey = id + "_title";
            m.TargetValue = target;
            m.UnlocksTrait = trait;
            return m;
        }

        [Test]
        public void MilestoneTracker_CompletesOncePublishesEventAndUnlocksTrait()
        {
            var def = MakeMilestone("milestone_survive_week", 7, StartingTraitId.FunctionalAlcoholic);
            try
            {
                var tracker = new MilestoneTracker(new[] { def });
                int events = 0;
                MilestoneCompletedEvent last = default;
                EventBus.Subscribe<MilestoneCompletedEvent>(e => { events++; last = e; });

                tracker.AddProgress("milestone_survive_week", 3);
                Assert.IsFalse(tracker.IsCompleted("milestone_survive_week"));
                tracker.AddProgress("milestone_survive_week", 4);
                Assert.IsTrue(tracker.IsCompleted("milestone_survive_week"));
                Assert.AreEqual(1, events);
                Assert.AreEqual("milestone_survive_week", last.MilestoneId);
                Assert.AreEqual(StartingTraitId.FunctionalAlcoholic, last.UnlockedTrait);
                Assert.IsTrue(tracker.UnlockedTraits.Contains(StartingTraitId.FunctionalAlcoholic));

                tracker.AddProgress("milestone_survive_week", 5);
                Assert.AreEqual(1, events);
                Assert.AreEqual(1, tracker.Count);
            }
            finally
            {
                Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void StartingTraitApplier_NoTentHardMode_LeavesTentNoneButCardboardStillSleepsAndSavesEvent()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var playerGo = new GameObject("Player");
            var tentGo = new GameObject("Tent");
            var cardboardGo = new GameObject("Cardboard");
            try
            {
                int sleptEvents = 0;
                EventBus.Subscribe<PlayerSleptEvent>(e => sleptEvents++);

                var runtime = playerGo.AddComponent<SurvivalRuntime>();
                runtime.ConfigureRuntime(cfg, null, null);
                var tent = tentGo.AddComponent<SleepSpotInteractable>();
                tent.Configure(false, TentState.Pitched);
                var cardboard = cardboardGo.AddComponent<SleepSpotInteractable>();
                cardboard.Configure(true, TentState.None);

                var effects = StartingTraitApplier.Apply(StartingTraitId.NoTentHardMode, runtime, tent, cardboard);
                Assert.IsTrue(effects.DisablesTent);
                Assert.AreEqual(TentState.None, tent.CurrentTentState);
                Assert.IsFalse(tent.CanInteract);
                Assert.IsTrue(cardboard.CanInteract);

                int dayBefore = runtime.CurrentDay;
                Assert.IsTrue(cardboard.TrySleep(runtime));
                Assert.AreEqual(dayBefore + 1, runtime.CurrentDay);
                Assert.AreEqual(1, sleptEvents);
            }
            finally
            {
                Object.DestroyImmediate(cardboardGo);
                Object.DestroyImmediate(tentGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void StartingTraitApplier_FunctionalAlcoholicAndExBoxer_ApplyExpectedInitialEffects()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var playerGo = new GameObject("Player");
            try
            {
                var runtime = playerGo.AddComponent<SurvivalRuntime>();
                runtime.ConfigureRuntime(cfg, null, null);
                Assert.AreEqual(1f, runtime.Addiction.GetLevel(AddictionAxis.Alcohol), 0.001f);

                var alcoholic = StartingTraitApplier.Apply(StartingTraitId.FunctionalAlcoholic, runtime, null, null);
                Assert.AreEqual(0.5f, alcoholic.AlcoholAddictionBonus, 0.001f);
                Assert.AreEqual(1.5f, runtime.Addiction.GetLevel(AddictionAxis.Alcohol), 0.001f);

                var boxer = StartingTraitApplier.GetEffects(StartingTraitId.ExBoxer);
                Assert.AreEqual(20f, boxer.MaxHealthBonus, 0.001f);
                Assert.AreEqual(1.25f, boxer.MeleeDamageMultiplier, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void SaveRoundTrip_PreservesProgressionSkillsMilestonesAndTrait()
        {
            string path = Path.Combine(_tempDir, "progression.json");
            var mgr = new SaveManager(path);
            var data = new GameSaveData
            {
                dayNumber = 9,
                walletCash = 500,
                level = 5,
                xp = 123,
                skillPoints = 2,
                startingTrait = StartingTraitId.NoTentHardMode
            };
            data.unlockedSkillIds.Add("skill_clinical_eye");
            data.unlockedSkillIds.Add("skill_auto_park");
            data.completedMilestoneIds.Add("milestone_survive_week");

            Assert.IsTrue(mgr.Save(data));
            Assert.IsTrue(mgr.TryLoad(out var loaded));
            Assert.AreEqual(5, loaded.level);
            Assert.AreEqual(123, loaded.xp);
            Assert.AreEqual(2, loaded.skillPoints);
            Assert.AreEqual(StartingTraitId.NoTentHardMode, loaded.startingTrait);
            CollectionAssert.AreEqual(new[] { "skill_clinical_eye", "skill_auto_park" }, loaded.unlockedSkillIds);
            CollectionAssert.AreEqual(new[] { "milestone_survive_week" }, loaded.completedMilestoneIds);
        }

        [Test]
        public void LegacyHito5Json_LoadsWithDefaultProgressionFields()
        {
            const string legacyJson = "{\"saveVersion\":1,\"dayNumber\":4,\"walletCash\":80,\"currentHour\":21.5}";
            var loaded = JsonUtility.FromJson<GameSaveData>(legacyJson);
            Assert.AreEqual(4, loaded.dayNumber);
            Assert.AreEqual(80, loaded.walletCash);
            Assert.AreEqual(1, loaded.level);
            Assert.AreEqual(0, loaded.xp);
            Assert.AreEqual(0, loaded.skillPoints);
            Assert.AreEqual(StartingTraitId.None, loaded.startingTrait);
            Assert.IsNotNull(loaded.unlockedSkillIds);
            Assert.AreEqual(0, loaded.unlockedSkillIds.Count);
            Assert.IsNotNull(loaded.completedMilestoneIds);
            Assert.AreEqual(0, loaded.completedMilestoneIds.Count);
        }

        [Test]
        public void ProgressionRuntime_RestoreProgressReappliesAutoParkAndMilestones()
        {
            var cfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
            var dispatchGo = new GameObject("Dispatch");
            var runtimeGo = new GameObject("ProgressionRuntime");
            try
            {
                var nodes = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
                var milestoneGuids = AssetDatabase.FindAssets("t:MilestoneSO", new[] { "Assets/_Project/ScriptableObjects/Progression" });
                var milestones = milestoneGuids.Select(g => AssetDatabase.LoadAssetAtPath<MilestoneSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

                var dispatch = dispatchGo.AddComponent<ParkingDispatchController>();
                var runtime = runtimeGo.AddComponent<ProgressionRuntime>();
                runtime.Configure(cfg, nodes, dispatch, milestones);

                runtime.RestoreProgress(3, 15, 1,
                    new[] { "skill_clinical_eye", "skill_auto_park" },
                    new[] { "milestone_survive_week" });

                Assert.AreEqual(3, runtime.State.Level);
                Assert.AreEqual(15, runtime.State.Xp);
                Assert.AreEqual(1, runtime.State.SkillPoints);
                Assert.IsTrue(runtime.SkillTree.IsUnlocked("skill_auto_park"));
                Assert.IsTrue(dispatch.AutoParkUnlocked);
                Assert.IsTrue(runtime.Milestones.IsCompleted("milestone_survive_week"));
            }
            finally
            {
                Object.DestroyImmediate(runtimeGo);
                Object.DestroyImmediate(dispatchGo);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
