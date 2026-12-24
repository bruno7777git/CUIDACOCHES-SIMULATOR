using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Prison;

namespace Cuidacoches.Tests.EditMode.Hito11
{
    public class PrisonSessionTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ArrestContext MakeContext(int baseFine = 60, bool policeAssault = false)
        {
            return new ArrestContext(
                "cop_1",
                ArrestReason.WitnessedCrime,
                policeAssault ? CrimeType.PoliceAssault : CrimeType.Assault,
                baseFine,
                confiscateContraband: true,
                wasPoliceAssault: policeAssault);
        }

        private static ItemSO MakeItem(string id, bool illegal)
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = id;
            item.IsIllegal = illegal;
            item.MaxStack = 5;
            return item;
        }

        [Test]
        public void PrisonSession_DurationClampedBetween30And90Seconds_EvenAfterFailedEscape()
        {
            var session = new PrisonSessionState(MakeContext(120), 0);

            Assert.GreaterOrEqual(session.BailCost, 80);
            Assert.LessOrEqual(session.BailCost, 350);
            Assert.GreaterOrEqual(session.RemainingSentenceSeconds, 30f);
            Assert.LessOrEqual(session.RemainingSentenceSeconds, 90f);

            float beforeCatch = session.RemainingSentenceSeconds;
            session.OnEscapeCaught();
            Assert.Greater(session.RemainingSentenceSeconds, beforeCatch);
            Assert.LessOrEqual(session.RemainingSentenceSeconds, 90f);
            Assert.LessOrEqual(session.BailCost, 350);

            int bailAfterFirst = session.BailCost;
            for (int i = 0; i < 12; i++) session.OnEscapeCaught();
            Assert.LessOrEqual(session.RemainingSentenceSeconds, 90f);
            Assert.LessOrEqual(session.BailCost, 350);
            Assert.GreaterOrEqual(session.BailCost, bailAfterFirst);
            Assert.AreEqual(13, session.EscapeFailures);
        }

        [Test]
        public void PrisonSession_ActivitiesReduceSentenceAndAwardXp()
        {
            var session = new PrisonSessionState(MakeContext(80), 0);
            float before = session.RemainingSentenceSeconds;

            int remaining = session.PerformActivity(15f, 15);

            Assert.AreEqual(before - 15f, session.RemainingSentenceSeconds, 0.01f);
            Assert.AreEqual(15, session.TotalXpAwarded);
            Assert.AreEqual(Mathf.RoundToInt(session.RemainingSentenceSeconds), remaining);
            Assert.IsFalse(session.HasEscapeTool);

            session.GrantEscapeTool();
            Assert.IsTrue(session.HasEscapeTool);

            Assert.IsTrue(session.SleepOnBunk());
            Assert.IsTrue(session.IsSentenceServed);
            Assert.AreEqual(0f, session.RemainingSentenceSeconds, 0.001f);
        }

        [Test]
        public void PrisonSession_ContrabandConfiscatedOnceLeavingLegalItemsIntact()
        {
            var legal = MakeItem("water", false);
            var illegalA = MakeItem("item_loot_radio", true);
            var illegalB = MakeItem("item_loot_wallet", true);
            var bag = new InventoryBag(8);
            try
            {
                Assert.IsTrue(bag.TryAdd(legal, 2));
                Assert.IsTrue(bag.TryAdd(illegalA, 1));
                Assert.IsTrue(bag.TryAdd(illegalB, 1));

                int removed = PrisonSessionState.ConfiscateContraband(bag);
                Assert.AreEqual(2, removed);
                Assert.AreEqual(0, bag.CountIllegalItems());
                Assert.AreEqual(2, bag.GetCount("water"));

                int secondPass = PrisonSessionState.ConfiscateContraband(bag);
                Assert.AreEqual(0, secondPass);
                Assert.AreEqual(2, bag.GetCount("water"));
            }
            finally
            {
                Object.DestroyImmediate(legal);
                Object.DestroyImmediate(illegalA);
                Object.DestroyImmediate(illegalB);
            }
        }
    }
}
