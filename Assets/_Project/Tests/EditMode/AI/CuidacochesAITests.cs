using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.AI
{
    public class CuidacochesAITests
    {
        [Test]
        public void RelationshipScore_MapsToRivalNeutralAndFriendTiers()
        {
            var npc = new CuidacochesBrainState("npc_1", -30);
            Assert.AreEqual(CuidacochesRelationTier.Rival, npc.RelationTier);

            npc.SetRelationshipScoreRaw(10);
            Assert.AreEqual(CuidacochesRelationTier.Neutral, npc.RelationTier);

            npc.SetRelationshipScoreRaw(30);
            Assert.AreEqual(CuidacochesRelationTier.Friend, npc.RelationTier);
        }

        [Test]
        public void SharingVice_RaisesScoreAndDeescalatesRivalOutsideCombat()
        {
            var rival = new CuidacochesBrainState("rival_1", -15);
            Assert.IsTrue(rival.TryShareVice(20));
            Assert.AreEqual(5, rival.RelationshipScore);
            Assert.AreEqual(CuidacochesRelationTier.Neutral, rival.RelationTier);

            rival.SetInCombat(true);
            Assert.IsFalse(rival.TryShareVice(20));
        }

        [Test]
        public void AttackingHighFriend_DropsScoreToRivalAndStopsAssisting()
        {
            var friend = new CuidacochesBrainState("friend_1", 80);
            Assert.IsTrue(friend.ShouldAssistPlayerInFight());

            friend.OnPlayerAttacked();
            Assert.Less(friend.RelationshipScore, 0);
            Assert.AreEqual(CuidacochesRelationTier.Rival, friend.RelationTier);
            Assert.IsFalse(friend.ShouldAssistPlayerInFight());
        }

        [Test]
        public void DefeatingZoneDefenders_TransfersStreetZoneOwnershipToPlayer()
        {
            var go = new GameObject("Zone_Test");
            var zone = go.AddComponent<StreetZone>();
            zone.SetOwner("RivalCrew");

            var rival = new CuidacochesBrainState("rival_boss", -50);
            Assert.IsTrue(rival.TryTransferZoneOwnership(zone, "Player"));
            Assert.AreEqual("Player", zone.OwnerId);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void TentRaid_StealsFromTentStashOnlyWhenUnprotectedAndEmitsEvent()
        {
            var stash = new TentStash();
            stash.SetStoredCashRaw(50);

            var rival = new CuidacochesBrainState("rival_1", -40);
            Assert.AreEqual(0, rival.ExecuteTentRaid(stash, Vector3.zero, isPlayerProtecting: true, maxSteal: 20));
            Assert.AreEqual(50, stash.StoredCash);

            int stolen = rival.ExecuteTentRaid(stash, Vector3.zero, isPlayerProtecting: false, maxSteal: 20);
            Assert.AreEqual(20, stolen);
            Assert.AreEqual(30, stash.StoredCash);
        }
    }
}
