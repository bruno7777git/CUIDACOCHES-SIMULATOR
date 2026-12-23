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
using Cuidacoches.Data.AI;
using Cuidacoches.Data.Combat;
using Cuidacoches.Data.Crime;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Hito4
{
    public class Hito4ContractsTests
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
        public void Hito4EnumsInterfacesAndEvents_ExistAndCarryExpectedValues()
        {
            Assert.AreEqual(NpcRole.Police, NpcRole.Police);
            Assert.AreEqual(NpcBrainState.KnockedOut, NpcBrainState.KnockedOut);
            Assert.AreEqual(CuidacochesRelationTier.Friend, CuidacochesRelationTier.Friend);
            Assert.AreEqual(ArrestReason.PoliceCombatKo, ArrestReason.PoliceCombatKo);

            var ctx = new ArrestContext("cop_1", ArrestReason.FriskContraband, CrimeType.IllegalPossession, 50, true, false);
            Assert.AreEqual("cop_1", ctx.OfficerId);
            Assert.AreEqual(50, ctx.BaseFine);
            Assert.IsTrue(typeof(IJailFlowHandler).IsInterface);

            var arrested = new PlayerArrestedEvent(40, 2, 4, ArrestReason.WitnessedCrime);
            Assert.AreEqual(40, arrested.FineAmount);

            var ko = new PlayerKnockedOutEvent("rival_1", 30, 1);
            Assert.AreEqual("rival_1", ko.AttackerId);

            var owner = new StreetZoneOwnerChangedEvent("zone_01", "RivalCrew", "Player");
            Assert.AreEqual("Player", owner.NewOwnerId);

            var alert = new PoliceAlertChangedEvent(true, 2, false);
            Assert.AreEqual(2, alert.WantedLevel);

            var tent = new TentThreatenedEvent(Vector3.one, "rival_1", 15);
            Assert.AreEqual(15, tent.StolenCash);

            var dmg = new NpcDamagedEvent("ped_1", NpcRole.Pedestrian, 12f, false, "Player");
            Assert.AreEqual(12f, dmg.Damage);

            var share = new SocialShareEvent("friend_1", 40, CuidacochesRelationTier.Friend);
            Assert.AreEqual(CuidacochesRelationTier.Friend, share.NewTier);
        }

        [Test]
        public void ScriptableObjectAssets_ExistAndMatchSpec()
        {
            string[] npcs = { "Npc_Pedestrian", "Npc_Police", "Npc_Rival", "Npc_Friend", "Npc_Shopkeeper" };
            foreach (var name in npcs)
            {
                var asset = AssetDatabase.LoadAssetAtPath<NpcArchetypeSO>($"Assets/_Project/ScriptableObjects/AI/{name}.asset");
                Assert.IsNotNull(asset, $"Missing {name}.asset");
                Assert.Greater(asset.MaxHealth, 0f);
            }

            var fists = AssetDatabase.LoadAssetAtPath<WeaponSO>("Assets/_Project/ScriptableObjects/Combat/Weapon_Fists.asset");
            Assert.IsNotNull(fists);
            Assert.IsFalse(fists.IsIllegal);
            Assert.AreEqual(0, fists.MaxDurability);

            var bottle = AssetDatabase.LoadAssetAtPath<WeaponSO>("Assets/_Project/ScriptableObjects/Combat/Weapon_Bottle.asset");
            Assert.IsNotNull(bottle);
            Assert.GreaterOrEqual(bottle.MaxDurability, 2);

            var stick = AssetDatabase.LoadAssetAtPath<WeaponSO>("Assets/_Project/ScriptableObjects/Combat/Weapon_Stick.asset");
            Assert.IsNotNull(stick);
            Assert.AreEqual(12, stick.MaxDurability);

            var chain = AssetDatabase.LoadAssetAtPath<WeaponSO>("Assets/_Project/ScriptableObjects/Combat/Weapon_BikeChain.asset");
            Assert.IsNotNull(chain);
            Assert.IsTrue(chain.IsIllegal);
            Assert.AreEqual(20, chain.MaxDurability);

            var spray = AssetDatabase.LoadAssetAtPath<WeaponSO>("Assets/_Project/ScriptableObjects/Combat/Weapon_PepperSpray.asset");
            Assert.IsNotNull(spray);
            Assert.IsTrue(spray.StunsTargets);
            Assert.AreEqual(5f, spray.StunDurationSeconds, 0.01f);
            Assert.AreEqual(4, spray.MaxDurability);

            string[] crimes =
            {
                "Crime_Vandalism", "Crime_PublicIndecency", "Crime_IllegalPossession",
                "Crime_Assault", "Crime_CivilianAssault", "Crime_VehicularAssault",
                "Crime_PoliceAssault", "Crime_CarTheft"
            };
            foreach (var name in crimes)
            {
                var crime = AssetDatabase.LoadAssetAtPath<CrimeDefinitionSO>($"Assets/_Project/ScriptableObjects/Crime/{name}.asset");
                Assert.IsNotNull(crime, $"Missing {name}.asset");
            }

            var policeAssault = AssetDatabase.LoadAssetAtPath<CrimeDefinitionSO>("Assets/_Project/ScriptableObjects/Crime/Crime_PoliceAssault.asset");
            Assert.IsTrue(policeAssault.SpawnsPoliceReinforcements);
        }

        [Test]
        public void LocalizationTables_ContainHito4KeysInSpanishAndEnglish()
        {
            var expected = new Dictionary<string, string[]>
            {
                ["UI_Strings"] = new[]
                {
                    "prompt_share_vice", "toast_arrested", "toast_ko_robbed",
                    "toast_zone_conquered", "toast_tent_raid", "toast_shop_closed",
                    "hud_wanted", "hud_searching", "toast_frisk_warning"
                },
                ["Items_Strings"] = new[]
                {
                    "weapon_fists", "weapon_bottle", "weapon_stick",
                    "weapon_bike_chain", "weapon_pepper_spray"
                },
                ["Barks_Strings"] = new[]
                {
                    "bark_police_move", "bark_police_frisk", "bark_police_chase",
                    "bark_rival_warning", "bark_friend_greet", "bark_friend_share",
                    "bark_ped_witness", "bark_shop_attacked"
                }
            };

            foreach (var kv in expected)
            {
                var col = LocalizationEditorSettings.GetStringTableCollection(kv.Key);
                Assert.IsNotNull(col, $"Missing collection {kv.Key}");
                var es = col.GetTable(new LocaleIdentifier("es")) as StringTable;
                var en = col.GetTable(new LocaleIdentifier("en")) as StringTable;
                Assert.IsNotNull(es);
                Assert.IsNotNull(en);
                foreach (var key in kv.Value)
                {
                    Assert.IsNotNull(es.GetEntry(key), $"Missing es {kv.Key}.{key}");
                    Assert.IsNotNull(en.GetEntry(key), $"Missing en {kv.Key}.{key}");
                }
            }
        }
    }
}
