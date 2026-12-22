using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Vehicles
{
    public class ValetSessionTests
    {
        [Test]
        public void TryLootAshtray_AllowsSingleLootOnly_AndFlagsCaughtWhenOwnerWatching()
        {
            var session = new ValetSession(Vector3.zero, maxRadiusMeters: 42f, baseValetTip: 60, hasAshtrayLoot: true, ashtrayCash: 18);

            Assert.IsTrue(session.TryLootAshtray(ownerHasLineOfSight: false, out int stolen, out bool caught));
            Assert.AreEqual(18, stolen);
            Assert.IsFalse(caught);

            // Second attempt must return false and zero cash (Review Focus #3)
            Assert.IsFalse(session.TryLootAshtray(ownerHasLineOfSight: false, out int stolen2, out bool caught2));
            Assert.AreEqual(0, stolen2);
            Assert.IsFalse(caught2);

            var caughtSession = new ValetSession(Vector3.zero, 42f, 60, true, 15);
            Assert.IsTrue(caughtSession.TryLootAshtray(ownerHasLineOfSight: true, out int _, out bool wasCaught));
            Assert.IsTrue(wasCaught);
            Assert.AreEqual(0, caughtSession.ComputeDeliveryTip(ParkingGrade.Millimetric, 0f));
        }

        [Test]
        public void EvaluateDistanceAndTriggerTheft_FiresOnlyOnceWhenExceedingRadius()
        {
            var session = new ValetSession(Vector3.zero, maxRadiusMeters: 30f, baseValetTip: 60, hasAshtrayLoot: true, ashtrayCash: 10);

            Assert.IsFalse(session.EvaluateDistanceAndTriggerTheft(new Vector3(0f, 0f, 25f)));
            Assert.IsTrue(session.EvaluateDistanceAndTriggerTheft(new Vector3(0f, 0f, 35f)));
            Assert.IsTrue(session.IsStolen);
            // Subsequent ticks do NOT re-trigger theft (Review Focus #5)
            Assert.IsFalse(session.EvaluateDistanceAndTriggerTheft(new Vector3(0f, 0f, 50f)));
        }

        [Test]
        public void ComputeDeliveryTip_RewardsCleanMillimetricValet_AndPenalizesDamage()
        {
            var session = new ValetSession(Vector3.zero, 42f, baseValetTip: 60, hasAshtrayLoot: false, ashtrayCash: 0);

            int perfect = session.ComputeDeliveryTip(ParkingGrade.Millimetric, damageRatio: 0f);
            int good = session.ComputeDeliveryTip(ParkingGrade.Good, damageRatio: 0f);
            int damaged = session.ComputeDeliveryTip(ParkingGrade.Good, damageRatio: 0.5f);
            int crashed = session.ComputeDeliveryTip(ParkingGrade.Crashed, damageRatio: 1f);

            Assert.Greater(perfect, good);
            Assert.Greater(good, damaged);
            Assert.AreEqual(0, crashed);
        }
    }
}
