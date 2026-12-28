using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Data.Survival;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Jobs;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Review
{
    public class ReviewPersistenceTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown()
        {
            EventBus.ClearAll();
            StartingTraitApplier.ResetForNewGame();
        }

        [Test]
        public void SurvivalState_Sleep_RestoresHungerAndThirstToFloor()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            try
            {
                var state = new SurvivalState(cfg);
                state.Hunger = 10f;
                state.Thirst = 20f;
                state.Energy = 5f;
                state.Stamina = 0f;

                state.Sleep(100f);

                Assert.AreEqual(55f, state.Hunger, 0.01f);
                Assert.AreEqual(55f, state.Thirst, 0.01f);
                Assert.AreEqual(100f, state.Energy, 0.01f);
                Assert.AreEqual(100f, state.Stamina, 0.01f);

                state.Hunger = 80f;
                state.Thirst = 90f;
                state.Sleep(60f);
                Assert.AreEqual(80f, state.Hunger, 0.01f, "Sleep no debe bajar hambre ya alta.");
                Assert.AreEqual(90f, state.Thirst, 0.01f, "Sleep no debe bajar sed ya alta.");
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void SaveManager_TryLoad_CorruptPrimaryFallsBackToBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cuidacoches_review_save_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "slot_0.json");
                File.WriteAllText(path, "{ corrupto !!!");
                File.WriteAllText(path + ".bak", "{\"saveVersion\":2,\"walletCash\":432,\"dayNumber\":6}");
                var mgr = new SaveManager(path);

                Assert.IsTrue(mgr.TryLoad(out var loaded));
                Assert.AreEqual(432, loaded.walletCash);
                Assert.AreEqual(6, loaded.dayNumber);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void SaveManager_TryLoad_InvalidVersionPrimaryFallsBackToTmp()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cuidacoches_review_savev_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "slot_0.json");
                File.WriteAllText(path, "{\"saveVersion\":99,\"walletCash\":1}");
                File.WriteAllText(path + ".tmp", "{\"saveVersion\":2,\"walletCash\":77}");
                var mgr = new SaveManager(path);

                Assert.IsTrue(mgr.TryLoad(out var loaded));
                Assert.AreEqual(77, loaded.walletCash);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void StartingTraitApplier_ResetForNewGame_ClearsStaticBonuses()
        {
            StartingTraitApplier.Apply(StartingTraitId.ExBoxer, null, null, null);
            Assert.AreEqual(20f, StartingTraitApplier.AppliedMaxHealthBonus, 0.001f);
            Assert.AreEqual(1.25f, StartingTraitApplier.AppliedMeleeMultiplier, 0.001f);

            StartingTraitApplier.ResetForNewGame();

            Assert.AreEqual(0f, StartingTraitApplier.AppliedMaxHealthBonus, 0.001f);
            Assert.AreEqual(1f, StartingTraitApplier.AppliedMeleeMultiplier, 0.001f);
        }

        [Test]
        public void TimeOfDaySystem_RestoreClock_SetsTimeAndPublishesBlockOnce()
        {
            var cfg = ScriptableObject.CreateInstance<TimeConfigSO>();
            var go = new GameObject("ReviewRestoreClock");
            int blockEvents = 0;
            void OnBlock(TimeBlockChangedEvent _) => blockEvents++;
            try
            {
                var time = go.AddComponent<TimeOfDaySystem>();
                time.Configure(cfg, null);
                EventBus.Subscribe<TimeBlockChangedEvent>(OnBlock);

                time.RestoreClock(3, 15f);

                Assert.AreEqual(3, time.Clock.DayNumber);
                Assert.AreEqual(15f, time.Clock.CurrentHour, 0.05f);
                Assert.AreEqual(1, blockEvents);
            }
            finally
            {
                EventBus.Unsubscribe<TimeBlockChangedEvent>(OnBlock);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void StatusEffectRunner_ExportAndRestore_PreservesRemainingTimeAndAftermath()
        {
            var hangover = ScriptableObject.CreateInstance<StatusEffectSO>();
            hangover.Id = "review_hangover";
            hangover.DurationSeconds = 50f;
            hangover.IsPositive = false;
            hangover.IsHangover = true;
            var drunk = ScriptableObject.CreateInstance<StatusEffectSO>();
            drunk.Id = "review_drunk";
            drunk.DurationSeconds = 10f;
            drunk.IsPositive = true;
            drunk.MeleeDamageMult = 1.35f;
            drunk.AftermathEffect = hangover;
            try
            {
                var runner = new StatusEffectRunner();
                runner.Apply(drunk);
                runner.Tick(3f);

                var exported = new List<StatusEffectSnapshot>();
                runner.ExportActive(exported);
                Assert.AreEqual(1, exported.Count);
                Assert.AreEqual("review_drunk", exported[0].EffectId);
                Assert.Greater(exported[0].RemainingSeconds, 6.5f);

                var restored = new StatusEffectRunner();
                int count = restored.RestoreActive(exported, id => id == drunk.Id ? drunk : null);
                Assert.AreEqual(1, count);
                Assert.AreEqual(1.35f, restored.MeleeDamageMultiplier, 0.001f);
                restored.Tick(8f);
                Assert.IsTrue(restored.HasHangover);
            }
            finally
            {
                Object.DestroyImmediate(drunk);
                Object.DestroyImmediate(hangover);
            }
        }

        [Test]
        public void TentStash_RestoreUpgrades_ExpandsSlotsBeforeRepopulating()
        {
            var stash = new TentStash();
            stash.RestoreUpgrades(extraStash: true, padlock: true, mattress: true);

            Assert.IsTrue(stash.HasExtraStash);
            Assert.IsTrue(stash.HasPadlock);
            Assert.IsTrue(stash.HasMattress);
            Assert.AreEqual(24, stash.Items.TotalSlots);

            var plain = new TentStash();
            plain.RestoreUpgrades(extraStash: false, padlock: false, mattress: false);
            Assert.AreEqual(12, plain.Items.TotalSlots);
        }

        [Test]
        public void MilestoneTracker_PartialProgress_ExportRestoreAndResetOnNewGame()
        {
            var mWeek = ScriptableObject.CreateInstance<MilestoneSO>();
            mWeek.MilestoneId = "milestone_survive_week";
            mWeek.TitleKey = "m_week";
            mWeek.TargetValue = 7;

            var mFriends = ScriptableObject.CreateInstance<MilestoneSO>();
            mFriends.MilestoneId = "milestone_three_friends";
            mFriends.TitleKey = "m_friends";
            mFriends.TargetValue = 3;

            int completedEvents = 0;
            void OnCompleted(MilestoneCompletedEvent _) => completedEvents++;
            EventBus.Subscribe<MilestoneCompletedEvent>(OnCompleted);
            try
            {
                var tracker = new MilestoneTracker(new[] { mWeek, mFriends });
                tracker.SetProgress("milestone_survive_week", 4);
                tracker.SetProgress("milestone_three_friends", 3);
                Assert.AreEqual(1, completedEvents);
                Assert.IsFalse(tracker.IsCompleted("milestone_survive_week"));
                Assert.IsTrue(tracker.IsCompleted("milestone_three_friends"));
                Assert.AreEqual(4, tracker.ProgressById["milestone_survive_week"]);

                var restored = new MilestoneTracker(new[] { mWeek, mFriends });
                restored.RestoreCompleted(new[] { "milestone_three_friends" });
                restored.RestoreProgress(new[]
                {
                    new KeyValuePair<string, int>("milestone_survive_week", 4),
                    new KeyValuePair<string, int>("milestone_three_friends", 2)
                });
                Assert.AreEqual(1, completedEvents, "RestoreProgress no debe disparar MilestoneCompletedEvent.");
                Assert.AreEqual(4, restored.GetProgress("milestone_survive_week"));
                Assert.IsFalse(restored.IsCompleted("milestone_survive_week"));
                Assert.IsTrue(restored.IsCompleted("milestone_three_friends"));
                Assert.AreEqual(3, restored.GetProgress("milestone_three_friends"));

                // Nueva partida limpia también el progreso parcial.
                restored.RestoreCompleted(System.Array.Empty<string>());
                Assert.AreEqual(0, restored.GetProgress("milestone_survive_week"));
                Assert.AreEqual(0, restored.Count);
            }
            finally
            {
                EventBus.Unsubscribe<MilestoneCompletedEvent>(OnCompleted);
                Object.DestroyImmediate(mWeek);
                Object.DestroyImmediate(mFriends);
            }
        }

        [Test]
        public void StreetJobBoard_RestoreCounters_PersistsCompletedAndExpiredCounts()
        {
            var board = new StreetJobBoard(StreetJobCatalog.CreateDefaultCatalog(), new ContactTrustState());
            board.RestoreCounters(7, 3);
            Assert.AreEqual(7, board.CompletedCount);
            Assert.AreEqual(3, board.ExpiredCount);

            board.RestoreCounters(-2, -5);
            Assert.AreEqual(0, board.CompletedCount);
            Assert.AreEqual(0, board.ExpiredCount);
        }

        [Test]
        public void BurnerPhoneState_AndGameBootstrap_SaveLoadRoundTrip_PreservesMessagesMilestonesAndJobCounters()
        {
            var phone = new BurnerPhoneState();
            var many = new List<BurnerPhoneMessage>();
            for (int i = 0; i < BurnerPhoneState.MaxPersistedMessages + 10; i++)
            {
                many.Add(new BurnerPhoneMessage
                {
                    Sender = $"s_{i}",
                    MessageKey = $"k_{i}",
                    IsRead = i % 2 == 0
                });
            }
            phone.RestoreMessages(many);
            Assert.AreEqual(BurnerPhoneState.MaxPersistedMessages, phone.Messages.Count);
            Assert.AreEqual("s_10", phone.Messages[0].Sender);
            Assert.AreEqual(many[many.Count - 1].Sender, phone.Messages[phone.Messages.Count - 1].Sender);
            Assert.AreEqual(many[many.Count - 1].IsRead, phone.Messages[phone.Messages.Count - 1].IsRead);

            string dir = Path.Combine(Path.GetTempPath(), "cuidacoches_e15_rt_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var go = new GameObject("E15BootstrapTest");
            var progGo = new GameObject("E15ProgressionTest");
            var jobsGo = new GameObject("E15JobsTest");
            var progCfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
            var milestone = ScriptableObject.CreateInstance<MilestoneSO>();
            milestone.MilestoneId = "milestone_survive_week";
            milestone.TitleKey = "m_week";
            milestone.TargetValue = 7;
            try
            {
                var progression = progGo.AddComponent<ProgressionRuntime>();
                progression.Configure(progCfg, null, null, new[] { milestone });
                progression.ReportMilestoneProgress("milestone_survive_week", 5);

                var jobs = jobsGo.AddComponent<StreetJobsRuntime>();
                jobs.Configure(null, new ContactTrustState(), StreetJobCatalog.CreateDefaultCatalog(), progression);
                jobs.Board.RestoreCounters(4, 2);

                var bootstrap = go.AddComponent<GameBootstrap>();
                bootstrap.ConfigureHito6(progression);
                var jobsField = typeof(GameBootstrap).GetProperty(nameof(GameBootstrap.StreetJobsRuntime));
                jobsField.SetValue(bootstrap, jobs);

                string savePath = Path.Combine(dir, "slot_0.json");
                bootstrap.SetSaveManager(new SaveManager(savePath));
                bootstrap.PhoneState.ReceiveMessage("Negro", "sms_job_negro_loot_1");
                bootstrap.PhoneState.MarkMessagesRead();
                bootstrap.PhoneState.ReceiveMessage("Cabo Sosa", "sms_cabo_sosa_raid_tipoff");

                Assert.IsTrue(bootstrap.SaveCurrentState());

                // Limpiar estado antes de cargar.
                bootstrap.PhoneState.ClearMessages();
                progression.RestoreProgress(1, 0, 0, System.Array.Empty<string>(), System.Array.Empty<string>());
                jobs.Board.ResetForNewGame();

                int restoredUnread = -1;
                void OnRestored(PhoneMessagesRestoredEvent evt) => restoredUnread = evt.UnreadCount;
                EventBus.Subscribe<PhoneMessagesRestoredEvent>(OnRestored);
                try
                {
                    Assert.IsTrue(bootstrap.LoadCurrentState());
                }
                finally
                {
                    EventBus.Unsubscribe<PhoneMessagesRestoredEvent>(OnRestored);
                }

                Assert.AreEqual(2, bootstrap.PhoneState.Messages.Count);
                Assert.IsTrue(bootstrap.PhoneState.Messages[0].IsRead);
                Assert.IsFalse(bootstrap.PhoneState.Messages[1].IsRead);
                Assert.AreEqual(1, bootstrap.PhoneState.UnreadCount);
                Assert.AreEqual(1, restoredUnread);
                Assert.AreEqual(5, progression.Milestones.GetProgress("milestone_survive_week"));
                Assert.AreEqual(4, jobs.Board.CompletedCount);
                Assert.AreEqual(2, jobs.Board.ExpiredCount);
            }
            finally
            {
                Object.DestroyImmediate(jobsGo);
                Object.DestroyImmediate(progGo);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(milestone);
                Object.DestroyImmediate(progCfg);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
