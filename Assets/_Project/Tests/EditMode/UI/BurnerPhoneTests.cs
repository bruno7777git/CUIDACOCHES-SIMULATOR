using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.UI
{
    public class BurnerPhoneTests
    {
        private sealed class FakeLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _map = new Dictionary<(string, string, string), string>();
            public void Add(string loc, string tbl, string key, string val) => _map[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string val) => _map.TryGetValue((loc, tbl, key), out val);
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void PhoneState_OpenBlockedDuringValetOrCleaningLeavesClosed()
        {
            var state = new BurnerPhoneState();
            Assert.IsFalse(state.TryOpen(isValetDriving: true, isCleaning: false));
            Assert.IsFalse(state.IsOpen);
            Assert.IsFalse(state.TryOpen(isValetDriving: false, isCleaning: true));
            Assert.IsFalse(state.IsOpen);
            Assert.IsTrue(state.TryOpen(isValetDriving: false, isCleaning: false));
            Assert.IsTrue(state.IsOpen);
            state.Close();
            Assert.IsFalse(state.IsOpen);
        }

        [Test]
        public void PhoneState_MessagesTabsAndUnreadCountWork()
        {
            var state = new BurnerPhoneState();
            state.ReceiveMessage("friend_1", "phone_msg_a");
            state.ReceiveMessage("event", "phone_msg_b");
            Assert.AreEqual(2, state.Messages.Count);
            Assert.AreEqual(2, state.UnreadCount);

            Assert.IsTrue(state.TryOpen(false, false));
            Assert.AreEqual(PhoneAppTab.Messages, state.ActiveTab);
            Assert.AreEqual(0, state.UnreadCount);

            state.SelectTab(PhoneAppTab.Map);
            Assert.AreEqual(PhoneAppTab.Map, state.ActiveTab);
            state.ReceiveMessage("friend_2", "phone_msg_c");
            Assert.AreEqual(1, state.UnreadCount);
            state.SelectTab(PhoneAppTab.Messages);
            Assert.AreEqual(0, state.UnreadCount);
            Assert.AreEqual(3, state.Messages.Count);
        }

        [Test]
        public void BurnerPhoneUI_BlockedToggleDoesNotLockCursorAndCloseRestoresPreviousState()
        {
            var playerGo = new GameObject("Player");
            var uiGo = new GameObject("PhoneUI");
            var panel = new GameObject("Panel");
            var header = new GameObject("Header").AddComponent<Text>();
            var content = new GameObject("Content").AddComponent<Text>();
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                var ui = uiGo.AddComponent<BurnerPhoneUI>();
                ui.Configure(new BurnerPhoneState(), fps, null, null, null, panel, header, content);

                Assert.IsFalse(ui.TogglePhone(isValetDriving: true, isCleaning: false));
                Assert.IsFalse(ui.State.IsOpen);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsFalse(panel.activeSelf);

                Assert.IsFalse(ui.TogglePhone(isValetDriving: false, isCleaning: true));
                Assert.IsFalse(ui.State.IsOpen);
                Assert.IsFalse(fps.IsMovementLocked);

                Assert.IsTrue(ui.TogglePhone(isValetDriving: false, isCleaning: false));
                Assert.IsTrue(ui.State.IsOpen);
                Assert.IsTrue(fps.IsMovementLocked);
                Assert.IsTrue(fps.IsPauseSuppressed);
                Assert.IsTrue(panel.activeSelf);

                ui.ClosePhone();
                Assert.IsFalse(ui.State.IsOpen);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsFalse(fps.IsPauseSuppressed);
                Assert.IsFalse(panel.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(content.gameObject);
                Object.DestroyImmediate(header.gameObject);
                Object.DestroyImmediate(panel);
                Object.DestroyImmediate(uiGo);
                Object.DestroyImmediate(playerGo);
            }
        }

        [Test]
        public void BurnerPhoneUI_UnlockFirstAvailableSkillIsDeterministicByBranchAndLevel()
        {
            var cfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
            var runtimeGo = new GameObject("ProgressionRuntime");
            var uiGo = new GameObject("PhoneUI");
            var panel = new GameObject("Panel");
            var header = new GameObject("Header").AddComponent<Text>();
            var content = new GameObject("Content").AddComponent<Text>();
            try
            {
                var nodes = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
                var runtime = runtimeGo.AddComponent<ProgressionRuntime>();
                runtime.Configure(cfg, nodes);
                runtime.State.SetRaw(3, 0, 2);

                var ui = uiGo.AddComponent<BurnerPhoneUI>();
                ui.Configure(new BurnerPhoneState(), null, null, null, runtime, panel, header, content);

                Assert.IsTrue(ui.UnlockFirstAvailableSkill());
                Assert.IsTrue(runtime.SkillTree.IsUnlocked("skill_clinical_eye"));
                Assert.IsTrue(ui.UnlockFirstAvailableSkill());
                Assert.IsTrue(runtime.SkillTree.IsUnlocked("skill_fast_rag"));
            }
            finally
            {
                Object.DestroyImmediate(content.gameObject);
                Object.DestroyImmediate(header.gameObject);
                Object.DestroyImmediate(panel);
                Object.DestroyImmediate(uiGo);
                Object.DestroyImmediate(runtimeGo);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void BurnerPhoneUI_UnlockSkillThroughProgressionTreeAndHudShowsLevelToastsAndBadge()
        {
            var cfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
            var runtimeGo = new GameObject("ProgressionRuntime");
            var uiGo = new GameObject("PhoneUI");
            var panel = new GameObject("Panel");
            var header = new GameObject("Header").AddComponent<Text>();
            var content = new GameObject("Content").AddComponent<Text>();
            var hudRoot = new GameObject("HudRoot");
            try
            {
                var nodes = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
                var runtime = runtimeGo.AddComponent<ProgressionRuntime>();
                runtime.Configure(cfg, nodes);
                runtime.State.SetRaw(3, 0, 2);

                var ui = uiGo.AddComponent<BurnerPhoneUI>();
                ui.Configure(new BurnerPhoneState(), null, null, null, runtime, panel, header, content);
                Assert.IsTrue(ui.UnlockSkill("skill_clinical_eye"));
                Assert.IsTrue(ui.UnlockSkill("skill_auto_park"));
                Assert.IsTrue(runtime.SkillTree.IsUnlocked("skill_auto_park"));
                Assert.IsFalse(ui.UnlockSkill("skill_auto_park"));

                var lookup = new FakeLookup();
                lookup.Add("es", "UI_Strings", "hud_day_morning", "Día {0} · Mañana");
                lookup.Add("es", "UI_Strings", "hud_level_xp", "Nv {0} · {1} XP");
                lookup.Add("es", "UI_Strings", "toast_level_up", "¡Subiste al nivel {0}!");
                lookup.Add("es", "UI_Strings", "toast_phone_message", "Mensaje nuevo");
                lookup.Add("es", "UI_Strings", "toast_milestone_completed", "¡Meta cumplida!");
                lookup.Add("es", "UI_Strings", "phone_unread_badge", "● {0}");
                var locale = new LocaleService(lookup);

                var money = new GameObject("Money").AddComponent<Text>();
                var prompt = new GameObject("Prompt").AddComponent<Text>();
                var day = new GameObject("Day").AddComponent<Text>();
                var toast = new GameObject("Toast").AddComponent<Text>();
                var levelText = new GameObject("Level").AddComponent<Text>();
                var badge = new GameObject("Badge").AddComponent<Text>();
                money.transform.SetParent(hudRoot.transform);
                prompt.transform.SetParent(hudRoot.transform);
                day.transform.SetParent(hudRoot.transform);
                toast.transform.SetParent(hudRoot.transform);
                levelText.transform.SetParent(hudRoot.transform);
                badge.transform.SetParent(hudRoot.transform);

                var hud = hudRoot.AddComponent<MinimalHudController>();
                hud.BindUi(locale, money, prompt, day, toast);
                hud.SetLevelXpText(levelText);
                hud.SetPhoneBadgeText(badge);

                EventBus.Publish(new XpGainedEvent(20, 55, 3));
                Assert.AreEqual("Nv 3 · 55 XP", levelText.text);
                EventBus.Publish(new LevelUpEvent(3, 2));
                Assert.AreEqual("¡Subiste al nivel 3!", toast.text);

                EventBus.Publish(new PhoneMessageReceivedEvent("friend_1", "phone_msg_a"));
                Assert.AreEqual("● 1", badge.text);
                Assert.AreEqual("Mensaje nuevo", toast.text);
                EventBus.Publish(new PhoneToggledEvent(true, PhoneAppTab.Messages));
                Assert.AreEqual(string.Empty, badge.text);

                EventBus.Publish(new MilestoneCompletedEvent("milestone_survive_week", "milestone_survive_week_title", StartingTraitId.FunctionalAlcoholic));
                Assert.AreEqual("¡Meta cumplida!", toast.text);
            }
            finally
            {
                Object.DestroyImmediate(hudRoot);
                Object.DestroyImmediate(content.gameObject);
                Object.DestroyImmediate(header.gameObject);
                Object.DestroyImmediate(panel);
                Object.DestroyImmediate(uiGo);
                Object.DestroyImmediate(runtimeGo);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
