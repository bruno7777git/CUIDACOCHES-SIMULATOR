using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Survival
{
    public class ExcretionAndScavengingTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Excretion_PeeDrainsBladder_PoopRequiresHoldAndSpawnsPropAndCrime()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var go = new GameObject("Player");
            var propPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);

            int crimeCount = 0;
            CrimeCommittedEvent lastCrime = default;
            int excCount = 0;
            ExcretionPerformedEvent lastExc = default;
            EventBus.Subscribe<CrimeCommittedEvent>(e => { crimeCount++; lastCrime = e; });
            EventBus.Subscribe<ExcretionPerformedEvent>(e => { excCount++; lastExc = e; });

            try
            {
                var surv = new SurvivalState(cfg);
                surv.ApplyDeltas(0f, 0f, 0f, 0f, 80f, 90f);
                var ctrl = go.AddComponent<ExcretionController>();
                ctrl.ConfigureRuntime(surv, null, null, null, null, propPrefab);

                // Pee works immediately
                Assert.IsTrue(ctrl.PerformPee(inPublicView: true));
                Assert.AreEqual(0f, surv.Bladder, 0.01f);
                Assert.AreEqual(1, crimeCount);
                Assert.AreEqual(CrimeType.PublicIndecency, lastCrime.CrimeType);
                Assert.IsFalse(lastExc.IsPoop);

                // Partial poop hold does not complete
                ctrl.TickPoopHold(held: true, 2.0f, inPublicView: true);
                Assert.AreEqual(90f, surv.Bowel, 0.01f);
                ctrl.TickPoopHold(held: false, 0.1f, inPublicView: true);
                Assert.AreEqual(1, excCount);

                // Full poop hold (~4s) drains bowel, spawns prop and emits crime
                ctrl.TickPoopHold(held: true, 4.1f, inPublicView: true);
                Assert.AreEqual(0f, surv.Bowel, 0.01f);
                Assert.AreEqual(2, crimeCount);
                Assert.AreEqual(2, excCount);
                Assert.IsTrue(lastExc.IsPoop);
                Assert.AreEqual(1, ctrl.SpawnedPoopCount);
            }
            finally
            {
                Object.DestroyImmediate(propPrefab);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Excretion_IsBlockedWhenValetOrPaused()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var go = new GameObject("Player");
            int excCount = 0;
            EventBus.Subscribe<ExcretionPerformedEvent>(_ => excCount++);
            try
            {
                var surv = new SurvivalState(cfg);
                surv.ApplyDeltas(0f, 0f, 0f, 0f, 90f, 90f);
                var ctrl = go.AddComponent<ExcretionController>();
                ctrl.ConfigureRuntime(surv, null, null, null, null, null);
                ctrl.SetBlocked(true);

                Assert.IsFalse(ctrl.PerformPee(true));
                ctrl.TickPoopHold(true, 5f, true);
                Assert.AreEqual(0, excCount);
                Assert.AreEqual(90f, surv.Bladder, 0.01f);
                Assert.AreEqual(90f, surv.Bowel, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void ScavengingItem_GivesFreeCigButtToBag_AndDisablesItself()
        {
            var go = new GameObject("CigButt");
            var item = ScriptableObject.CreateInstance<ConsumableItemSO>();
            item.Id = "cig_butt"; item.MaxStack = 10;
            try
            {
                var bag = new InventoryBag(6);
                var scavenge = go.AddComponent<ScavengingItem>();
                scavenge.Configure(item);
                Assert.IsTrue(scavenge.CanInteract);
                Assert.IsTrue(scavenge.TryPickup(bag));
                Assert.AreEqual(1, bag.GetCount("cig_butt"));
                Assert.IsFalse(scavenge.CanInteract);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(item);
            }
        }
    }
}
