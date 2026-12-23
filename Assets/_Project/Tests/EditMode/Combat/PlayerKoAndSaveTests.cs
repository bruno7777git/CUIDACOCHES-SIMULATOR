using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Save;

namespace Cuidacoches.Tests.EditMode.Combat
{
    public class PlayerKoAndSaveTests
    {
        [Test]
        public void RivalKo_StealsBetween40And60PercentCashAndKeepsTentStash()
        {
            var wallet = new WalletSystem(100);
            var bag = new InventoryBag(6);
            var stash = new TentStash();
            stash.SetStoredCashRaw(200);

            KoOutcome outcome = PlayerKoResolver.ResolveKo(
                causedByPolice: false,
                attackerId: "rival_1",
                wallet: wallet,
                inventory: bag,
                stealPercent01: 0.50f,
                jailHandler: new QuickFineJailHandler(wallet, bag),
                policeContext: default);

            Assert.IsFalse(outcome.HandledByPolice);
            Assert.AreEqual(50, outcome.CashLost);
            Assert.AreEqual(50, wallet.Balance);
            Assert.AreEqual(200, stash.StoredCash);
            Assert.AreEqual(0.25f, outcome.WakeHealthRatio, 0.001f);
        }

        [Test]
        public void RivalKo_WithZeroCashLeavesZeroAndWakesAt25PercentHealth()
        {
            var wallet = new WalletSystem(0);
            var bag = new InventoryBag(6);

            KoOutcome outcome = PlayerKoResolver.ResolveKo(false, "rival_1", wallet, bag, 0.5f, null, default);
            Assert.AreEqual(0, outcome.CashLost);
            Assert.AreEqual(0, wallet.Balance);
            Assert.AreEqual(0.25f, outcome.WakeHealthRatio, 0.001f);
        }

        [Test]
        public void PoliceKo_CallsJailHandlerAndNeverAppliesRivalSteal()
        {
            var wallet = new WalletSystem(100);
            var bag = new InventoryBag(6);
            var jail = new QuickFineJailHandler(wallet, bag);
            var ctx = new ArrestContext("cop_1", ArrestReason.PoliceCombatKo, CrimeType.PoliceAssault, 30, true, true);

            KoOutcome outcome = PlayerKoResolver.ResolveKo(true, "cop_1", wallet, bag, 0.5f, jail, ctx);
            Assert.IsTrue(outcome.HandledByPolice);
            Assert.AreEqual(60, outcome.CashLost); // multa doble por PoliceAssault
            Assert.AreEqual(40, wallet.Balance);
        }

        [Test]
        public void SaveRoundTrip_PreservesNpcRelationshipsAndZoneOwners()
        {
            var data = new GameSaveData();
            data.npcRelationships.Add(new SavedNpcRelationship { npcId = "friend_1", relationshipScore = 65 });
            data.zoneOwners.Add(new SavedZoneOwner { zoneId = "zone_01", ownerId = "Player" });

            string json = JsonUtility.ToJson(data);
            var loaded = JsonUtility.FromJson<GameSaveData>(json);
            Assert.AreEqual(1, loaded.npcRelationships.Count);
            Assert.AreEqual(65, loaded.npcRelationships[0].relationshipScore);
            Assert.AreEqual(1, loaded.zoneOwners.Count);
            Assert.AreEqual("Player", loaded.zoneOwners[0].ownerId);
        }

        [Test]
        public void LegacyHito3Json_LoadsCleanlyWithEmptyNewLists()
        {
            string legacyJson = "{\"saveVersion\":1,\"dayNumber\":3,\"walletCash\":45}";
            var loaded = JsonUtility.FromJson<GameSaveData>(legacyJson);
            Assert.AreEqual(3, loaded.dayNumber);
            Assert.AreEqual(45, loaded.walletCash);
            Assert.IsNotNull(loaded.npcRelationships);
            Assert.IsNotNull(loaded.zoneOwners);
            Assert.AreEqual(0, loaded.npcRelationships.Count);
            Assert.AreEqual(0, loaded.zoneOwners.Count);
        }
    }
}
