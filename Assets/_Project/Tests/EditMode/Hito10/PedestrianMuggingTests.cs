using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Tests.EditMode.Hito10
{
    public class PedestrianMuggingTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ItemSO MakeItem(string id, ItemCategory category, GearSlot gearSlot = GearSlot.None)
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = id;
            item.Category = category;
            item.GearSlot = gearSlot;
            item.MaxStack = 1;
            item.Price = 20;
            item.SellValue = 10;
            return item;
        }

        private static PlayerEquipmentState MakeEquipment(bool withWeapon, ItemSO weapon = null, ItemSO mask = null)
        {
            var bag = new InventoryBag(6);
            ItemSO weaponItem = weapon;
            if (withWeapon)
            {
                if (weaponItem == null)
                {
                    weaponItem = MakeItem("weapon_bottle", ItemCategory.Weapon);
                }
                bag.TryAdd(weaponItem, 1);
            }
            if (mask != null) bag.TryAdd(mask, 1);
            var equipment = new PlayerEquipmentState(bag);
            int weaponSlot = bag.FindItemSlot(weaponItem != null ? weaponItem.Id : "__none__");
            equipment.SelectHotbarSlot(weaponSlot);
            if (mask != null) equipment.ToggleMask();
            return equipment;
        }

        private static GameObject MakePedestrian(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.AddComponent<NpcBrain>();
            go.AddComponent<Damageable>().Configure(name, NpcRole.Pedestrian, 50f);
            go.AddComponent<PedestrianAI>();
            return go;
        }

        [Test]
        public void Mugging_WithoutEquippedWeapon_IsBlockedAndAllowsMeleeShove()
        {
            var noWeaponEquip = MakeEquipment(false);
            var targetNoWeapon = MakePedestrian("PedShove", new Vector3(0f, 0f, 1.2f));
            targetNoWeapon.AddComponent<BoxCollider>();
            var playerMeleeGo = new GameObject("PlayerMelee");
            var cameraGo = new GameObject("MeleeCamera");
            cameraGo.AddComponent<Camera>();
            var weaponEquip = MakeEquipment(true);
            var targetWeapon = MakePedestrian("PedMug", new Vector3(20f, 0f, 1.2f));
            targetWeapon.AddComponent<BoxCollider>();
            var playerMugGo = new GameObject("PlayerMug");
            var mugCameraGo = new GameObject("MugCamera");
            mugCameraGo.AddComponent<Camera>();
            try
            {
                Physics.SyncTransforms();
                var muggingNoWeapon = playerMeleeGo.AddComponent<PedestrianMuggingController>();
                muggingNoWeapon.Configure(noWeaponEquip, new WalletSystem(0), null, cameraGo.GetComponent<Camera>(), "urbano");
                Assert.IsFalse(muggingNoWeapon.TryMug(targetNoWeapon.GetComponent<PedestrianAI>()));

                var melee = playerMeleeGo.AddComponent<MeleeCombatController>();
                melee.Configure(cameraGo.GetComponent<Camera>(), null, null);
                melee.BindEquipment(noWeaponEquip);
                float healthBefore = targetNoWeapon.GetComponent<Damageable>().State.Health;
                Assert.IsTrue(melee.TryContextAction());
                Assert.Less(targetNoWeapon.GetComponent<Damageable>().State.Health, healthBefore, "Sin arma, F sigue empujando");

                Physics.SyncTransforms();
                var mugging = playerMugGo.AddComponent<PedestrianMuggingController>();
                var wallet = new WalletSystem(0);
                mugging.Configure(weaponEquip, wallet, null, mugCameraGo.GetComponent<Camera>(), "urbano");
                mugging.ReactionRollOverride = 0.1f;
                var meleeWithWeapon = playerMugGo.AddComponent<MeleeCombatController>();
                meleeWithWeapon.Configure(mugCameraGo.GetComponent<Camera>(), null, null);
                meleeWithWeapon.BindEquipment(weaponEquip);
                float targetHealthBefore = targetWeapon.GetComponent<Damageable>().State.Health;
                var mugged = new List<PedestrianMuggedEvent>();
                EventBus.Subscribe<PedestrianMuggedEvent>(mugged.Add);

                Assert.IsTrue(meleeWithWeapon.TryContextAction());
                Assert.AreEqual(1, mugged.Count, "Con arma, F ejecuta Asalto y no empuja");
                Assert.AreEqual(targetHealthBefore, targetWeapon.GetComponent<Damageable>().State.Health);
                Assert.Greater(wallet.Balance, 0);
                EventBus.Unsubscribe<PedestrianMuggedEvent>(mugged.Add);
            }
            finally
            {
                Object.DestroyImmediate(playerMeleeGo);
                Object.DestroyImmediate(cameraGo);
                Object.DestroyImmediate(targetNoWeapon);
                Object.DestroyImmediate(playerMugGo);
                Object.DestroyImmediate(mugCameraGo);
                Object.DestroyImmediate(targetWeapon);
            }
        }

        [Test]
        public void Mugging_AllThreeOutcomes_ProduceExpectedState()
        {
            var equip = MakeEquipment(true);
            Assert.AreEqual(MuggingOutcome.Surrendered, PedestrianMuggingResolver.Resolve("urbano", 0.1f, true).Outcome);
            var foughtPeligroso = PedestrianMuggingResolver.Resolve("peligroso", 0.4f, true);
            Assert.AreEqual(MuggingOutcome.FoughtBack, foughtPeligroso.Outcome);
            Assert.AreEqual(MuggingOutcome.Surrendered, PedestrianMuggingResolver.Resolve("urbano", 0.4f, true).Outcome);
            var fled = PedestrianMuggingResolver.Resolve("urbano", 0.95f, true);
            Assert.AreEqual(MuggingOutcome.Fled, fled.Outcome);
            Assert.AreEqual(22f, fled.AlertRadiusMeters, 0.001f);
            Assert.IsFalse(PedestrianMuggingResolver.Resolve("urbano", 0.1f, false).Allowed);

            var surrenderTarget = MakePedestrian("PedSurrender", new Vector3(40f, 0f, 0f));
            var fightTarget = MakePedestrian("PedFight", new Vector3(50f, 0f, 0f));
            var fleeTarget = MakePedestrian("PedFlee", new Vector3(60f, 0f, 0f));
            var go = new GameObject("MuggingOutcomes");
            try
            {
                var controller = go.AddComponent<PedestrianMuggingController>();
                var wallet = new WalletSystem(0);
                var events = new List<PedestrianMuggedEvent>();
                EventBus.Subscribe<PedestrianMuggedEvent>(events.Add);

                controller.Configure(equip, wallet, null, null, "urbano");
                controller.ReactionRollOverride = 0.1f;
                Assert.IsTrue(controller.TryMug(surrenderTarget.GetComponent<PedestrianAI>()));
                Assert.Greater(wallet.Balance, 0);
                Assert.AreEqual("PedSurrender", events[events.Count - 1].NpcId);
                Assert.AreEqual(MuggingOutcome.Surrendered, events[events.Count - 1].Outcome);
                Assert.Greater(events[events.Count - 1].CashTaken, 0);

                controller.SetNeighborhood("peligroso");
                controller.ReactionRollOverride = 0.4f;
                Assert.IsTrue(controller.TryMug(fightTarget.GetComponent<PedestrianAI>()));
                Assert.AreEqual(NpcBrainState.Combat, fightTarget.GetComponent<NpcBrain>().CurrentState);
                Assert.AreEqual(MuggingOutcome.FoughtBack, events[events.Count - 1].Outcome);

                controller.SetNeighborhood("urbano");
                controller.ReactionRollOverride = 0.95f;
                Assert.IsTrue(controller.TryMug(fleeTarget.GetComponent<PedestrianAI>()));
                Assert.AreEqual(NpcBrainState.Flee, fleeTarget.GetComponent<NpcBrain>().CurrentState);
                Assert.AreEqual(MuggingOutcome.Fled, events[events.Count - 1].Outcome);
                EventBus.Unsubscribe<PedestrianMuggedEvent>(events.Add);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(surrenderTarget);
                Object.DestroyImmediate(fightTarget);
                Object.DestroyImmediate(fleeTarget);
            }
        }

        [Test]
        public void Mugging_PublishesCrimeEventWithCurrentMaskFlag()
        {
            var mask = MakeItem("item_mask_bandana", ItemCategory.Gear, GearSlot.FaceMask);
            var equip = MakeEquipment(true, null, mask);
            Assert.IsTrue(equip.IsMasked);
            var target = MakePedestrian("PedMasked", new Vector3(70f, 0f, 0f));
            var go = new GameObject("MuggingMask");
            try
            {
                var controller = go.AddComponent<PedestrianMuggingController>();
                controller.Configure(equip, new WalletSystem(0), null, null, "urbano");
                controller.ReactionRollOverride = 0.1f;
                var crimes = new List<CrimeCommittedEvent>();
                EventBus.Subscribe<CrimeCommittedEvent>(crimes.Add);

                Assert.IsTrue(controller.TryMug(target.GetComponent<PedestrianAI>()));

                Assert.AreEqual(1, crimes.Count);
                Assert.AreEqual(CrimeType.Mugging, crimes[0].CrimeType);
                Assert.IsTrue(crimes[0].CulpritMasked);
                Assert.AreEqual("Player", crimes[0].CulpritId);
                EventBus.Unsubscribe<CrimeCommittedEvent>(crimes.Add);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(mask);
            }
        }
    }
}
