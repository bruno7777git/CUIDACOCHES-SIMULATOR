using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Hito6
{
    public class Hito6ContractsTests
    {
        [Test]
        public void Phase2Hooks_RemainIntactAndUnchanged()
        {
            Assert.AreEqual(GearSlot.FaceMask, GearSlot.FaceMask);
            Assert.AreEqual(TransactionSource.Gambling, TransactionSource.Gambling);
            var crime = new CrimeCommittedEvent(CrimeType.Vandalism, Vector3.zero, "Player", 10f, culpritMasked: true);
            Assert.IsTrue(crime.CulpritMasked);
            Assert.IsTrue(typeof(IVehicleLockpickMinigame).IsInterface);
            Assert.IsNotNull(typeof(StreetZone).GetProperty("AssignedWorkerIds"));
        }

        [Test]
        public void Hito6EnumsAndEvents_ExistAndCarryExpectedValues()
        {
            Assert.AreEqual(SkillBranch.LaburoYChamuyo, SkillBranch.LaburoYChamuyo);
            Assert.AreEqual(SkillBranch.CalleYPinas, SkillBranch.CalleYPinas);
            Assert.AreEqual(SkillBranch.SupervivenciaYVicio, SkillBranch.SupervivenciaYVicio);
            Assert.AreEqual(StartingTraitId.NoTentHardMode, StartingTraitId.NoTentHardMode);
            Assert.AreEqual(PhoneAppTab.Skills, PhoneAppTab.Skills);
            Assert.AreEqual(SfxCueId.PhoneBuzz, SfxCueId.PhoneBuzz);

            var xp = new XpGainedEvent(25, 40, 2);
            Assert.AreEqual(25, xp.Amount);
            Assert.AreEqual(40, xp.CurrentXp);
            Assert.AreEqual(2, xp.Level);

            var lvl = new LevelUpEvent(3, 2);
            Assert.AreEqual(3, lvl.NewLevel);
            Assert.AreEqual(2, lvl.SkillPoints);

            var unlocked = new SkillUnlockedEvent("skill_auto_park", SkillBranch.LaburoYChamuyo);
            Assert.AreEqual("skill_auto_park", unlocked.SkillId);

            var milestone = new MilestoneCompletedEvent("milestone_survive_week", "milestone_survive_week_title", StartingTraitId.FunctionalAlcoholic);
            Assert.AreEqual(StartingTraitId.FunctionalAlcoholic, milestone.UnlockedTrait);

            var phone = new PhoneToggledEvent(true, PhoneAppTab.Messages);
            Assert.IsTrue(phone.IsOpen);
            Assert.AreEqual(PhoneAppTab.Messages, phone.ActiveTab);

            var msg = new PhoneMessageReceivedEvent("friend_1", "phone_msg_event");
            Assert.AreEqual("friend_1", msg.Sender);

            var sfx = new PlaySfxEvent(SfxCueId.Coin, Vector3.zero, 0.8f);
            Assert.AreEqual(0.8f, sfx.Volume, 0.001f);
        }

        [Test]
        public void ProgressionConfig_AndAllSkillMilestoneTraitAssets_ExistAndMatchPlan()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<ProgressionConfigSO>("Assets/_Project/ScriptableObjects/Progression/ProgressionConfig.asset");
            Assert.IsNotNull(cfg);
            Assert.AreEqual(20, cfg.MaxLevel);
            Assert.AreEqual(100f, cfg.BaseXp, 0.001f);
            Assert.AreEqual(1.45f, cfg.Exponent, 0.001f);
            Assert.AreEqual(25, cfg.XpMillimetric);
            Assert.AreEqual(12, cfg.XpGood);
            Assert.AreEqual(3, cfg.XpPoor);
            Assert.AreEqual(40, cfg.XpValet);
            Assert.AreEqual(15, cfg.XpWindshield);
            Assert.AreEqual(35, cfg.XpRivalKo);
            Assert.AreEqual(60, cfg.XpCityEvent);
            Assert.AreEqual(10, cfg.XpCarScratch);

            var guids = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" });
            Assert.AreEqual(19, guids.Length);
            var byId = new Dictionary<string, SkillNodeSO>();
            int branchA = 0, branchB = 0, branchC = 0;
            foreach (var guid in guids)
            {
                var node = AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(node);
                Assert.IsFalse(string.IsNullOrEmpty(node.SkillId));
                Assert.IsFalse(string.IsNullOrEmpty(node.DisplayNameKey));
                Assert.IsFalse(string.IsNullOrEmpty(node.DescriptionKey));
                Assert.IsFalse(byId.ContainsKey(node.SkillId), $"Duplicate skill {node.SkillId}");
                byId[node.SkillId] = node;
                if (node.Branch == SkillBranch.LaburoYChamuyo) branchA++;
                else if (node.Branch == SkillBranch.CalleYPinas) branchB++;
                else branchC++;
            }
            Assert.AreEqual(7, branchA);
            Assert.AreEqual(6, branchB);
            Assert.AreEqual(6, branchC);

            Assert.IsTrue(byId.ContainsKey("skill_auto_park"));
            var autoPark = byId["skill_auto_park"];
            Assert.AreEqual(SkillBranch.LaburoYChamuyo, autoPark.Branch);
            Assert.AreEqual(3, autoPark.RequiredLevel);
            Assert.IsTrue(autoPark.UnlocksAutoPark);
            Assert.IsFalse(string.IsNullOrEmpty(autoPark.PrerequisiteSkillId));

            var mGuids = AssetDatabase.FindAssets("t:MilestoneSO", new[] { "Assets/_Project/ScriptableObjects/Progression" });
            Assert.AreEqual(4, mGuids.Length);
            foreach (var guid in mGuids)
            {
                var m = AssetDatabase.LoadAssetAtPath<MilestoneSO>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(m);
                Assert.IsFalse(string.IsNullOrEmpty(m.MilestoneId));
                Assert.Greater(m.TargetValue, 0);
                Assert.IsFalse(string.IsNullOrEmpty(m.TitleKey));
            }

            var tGuids = AssetDatabase.FindAssets("t:StartingTraitSO", new[] { "Assets/_Project/ScriptableObjects/Progression" });
            Assert.AreEqual(3, tGuids.Length);
            var traitIds = new HashSet<StartingTraitId>();
            foreach (var guid in tGuids)
            {
                var t = AssetDatabase.LoadAssetAtPath<StartingTraitSO>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(t);
                traitIds.Add(t.TraitId);
                Assert.IsFalse(string.IsNullOrEmpty(t.DisplayNameKey));
                Assert.IsFalse(string.IsNullOrEmpty(t.DescriptionKey));
            }
            Assert.IsTrue(traitIds.Contains(StartingTraitId.FunctionalAlcoholic));
            Assert.IsTrue(traitIds.Contains(StartingTraitId.ExBoxer));
            Assert.IsTrue(traitIds.Contains(StartingTraitId.NoTentHardMode));
        }

        [Test]
        public void Localization_ContainsSkillsTableAndHito6UiKeysInSpanishAndEnglish()
        {
            var skillsCol = LocalizationEditorSettings.GetStringTableCollection("Skills_Strings");
            Assert.IsNotNull(skillsCol, "Missing Skills_Strings collection");
            var skillsEs = skillsCol.GetTable(new LocaleIdentifier("es")) as StringTable;
            var skillsEn = skillsCol.GetTable(new LocaleIdentifier("en")) as StringTable;
            Assert.IsNotNull(skillsEs);
            Assert.IsNotNull(skillsEn);

            var guids = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" });
            foreach (var guid in guids)
            {
                var node = AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(skillsEs.GetEntry(node.DisplayNameKey), $"Missing es {node.DisplayNameKey}");
                Assert.IsNotNull(skillsEn.GetEntry(node.DisplayNameKey), $"Missing en {node.DisplayNameKey}");
                Assert.IsNotNull(skillsEs.GetEntry(node.DescriptionKey), $"Missing es {node.DescriptionKey}");
                Assert.IsNotNull(skillsEn.GetEntry(node.DescriptionKey), $"Missing en {node.DescriptionKey}");
            }

            var uiCol = LocalizationEditorSettings.GetStringTableCollection("UI_Strings");
            var es = uiCol.GetTable(new LocaleIdentifier("es")) as StringTable;
            var en = uiCol.GetTable(new LocaleIdentifier("en")) as StringTable;
            string[] keys =
            {
                "hud_level_xp", "toast_level_up", "toast_milestone_completed", "toast_skill_unlocked",
                "phone_title", "phone_tab_messages", "phone_tab_map", "phone_tab_skills", "phone_tab_stats",
                "phone_unlock_skill", "phone_no_skills", "phone_messages_empty", "phone_unread_badge",
                "phone_map_hint", "phone_stats_hint", "toast_phone_message",
                "milestone_survive_week_title", "milestone_buy_moped_title", "milestone_match_day_5000_title", "milestone_three_friends_title",
                "trait_functional_alcoholic_name", "trait_functional_alcoholic_desc",
                "trait_ex_boxer_name", "trait_ex_boxer_desc",
                "trait_no_tent_hard_mode_name", "trait_no_tent_hard_mode_desc"
            };
            foreach (var key in keys)
            {
                Assert.IsNotNull(es.GetEntry(key), $"Missing es UI_Strings.{key}");
                Assert.IsNotNull(en.GetEntry(key), $"Missing en UI_Strings.{key}");
            }
        }
    }
}
