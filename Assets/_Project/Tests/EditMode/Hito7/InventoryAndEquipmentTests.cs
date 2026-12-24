using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Tests.EditMode.Hito7
{
    public class InventoryAndEquipmentTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ItemSO MakeItem(string id, ItemCategory category, GearSlot gear = GearSlot.None, int maxStack = 5)
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = id;
            item.Category = category;
            item.GearSlot = gear;
            item.MaxStack = maxStack;
            return item;
        }

        [Test]
        public void Equipment_SelectingWeaponSlot_UpdatesMeleeDamageAndHasWeapon()
        {
            var go = new GameObject("MeleeTest");
            var weapon = ScriptableObject.CreateInstance<WeaponSO>();
            weapon.Id = "stick";
            weapon.Category = ItemCategory.Weapon;
            weapon.DamageLight = 25f;
            weapon.DamageHeavy = 40f;
            weapon.MaxStack = 1;
            try
            {
                var bag = new InventoryBag(4);
                Assert.IsTrue(bag.TryAdd(weapon, 1));
                var equipment = new PlayerEquipmentState(bag);
                var melee = go.AddComponent<MeleeCombatController>();
                melee.BindEquipment(equipment);
                float baseDamage = melee.GetCurrentDamage(false);

                equipment.SelectHotbarSlot(0);

                Assert.IsTrue(equipment.HasWeaponEquipped);
                Assert.AreSame(weapon, equipment.GetEquippedWeapon());
                Assert.Greater(melee.GetCurrentDamage(false), baseDamage);
                Assert.AreEqual(25f, melee.GetCurrentDamage(false), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(weapon);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Equipment_RemovingEquippedWeaponOrMask_ClearsSafely()
        {
            var weapon = MakeItem("stick", ItemCategory.Weapon, maxStack: 1);
            var mask = MakeItem("mask", ItemCategory.Gear, GearSlot.FaceMask, maxStack: 1);
            try
            {
                var bag = new InventoryBag(4);
                bag.TryAdd(weapon, 1);
                bag.TryAdd(mask, 1);
                var equipment = new PlayerEquipmentState(bag);
                equipment.SelectHotbarSlot(0);
                Assert.IsTrue(equipment.ToggleMask());
                Assert.IsTrue(equipment.HasWeaponEquipped);
                Assert.IsTrue(equipment.IsMasked);

                bag.RemoveAtSlot(0, 1);
                bag.RemoveAtSlot(1, 1);

                Assert.DoesNotThrow(() => equipment.ReconcileWithInventory(bag));
                Assert.IsFalse(equipment.HasWeaponEquipped);
                Assert.IsNull(equipment.GetEquippedWeapon());
                Assert.IsFalse(equipment.IsMasked);
            }
            finally
            {
                Object.DestroyImmediate(weapon);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void Equipment_ToggleMask_RequiresMaskItemAndPublishesEvent()
        {
            var mask = MakeItem("mask", ItemCategory.Gear, GearSlot.FaceMask, maxStack: 1);
            var events = new List<EquipmentChangedEvent>();
            EventBus.Subscribe<EquipmentChangedEvent>(events.Add);
            try
            {
                var bag = new InventoryBag(4);
                var equipment = new PlayerEquipmentState(bag);
                Assert.IsFalse(equipment.ToggleMask());
                Assert.IsFalse(equipment.IsMasked);
                Assert.AreEqual(0, events.Count);

                bag.TryAdd(mask, 1);
                equipment.ReconcileWithInventory(bag);
                Assert.IsTrue(equipment.ToggleMask());
                Assert.IsTrue(equipment.IsMasked);
                Assert.AreEqual(1, events.Count);
                Assert.AreEqual(GearSlot.FaceMask, events[0].Slot);
                Assert.AreEqual("mask", events[0].ItemId);
                Assert.IsTrue(events[0].Equipped);

                Assert.IsTrue(equipment.ToggleMask());
                Assert.IsFalse(equipment.IsMasked);
                Assert.AreEqual(2, events.Count);
                Assert.IsFalse(events[1].Equipped);
            }
            finally
            {
                EventBus.Unsubscribe<EquipmentChangedEvent>(events.Add);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void Equipment_RemovingEquippedMask_WhileAnotherMaskRemains_UnequipsSafely()
        {
            var maskA = MakeItem("mask_a", ItemCategory.Gear, GearSlot.FaceMask, maxStack: 1);
            var maskB = MakeItem("mask_b", ItemCategory.Gear, GearSlot.FaceMask, maxStack: 1);
            try
            {
                var bag = new InventoryBag(4);
                bag.TryAdd(maskA, 1);
                var equipment = new PlayerEquipmentState(bag);
                Assert.IsTrue(equipment.ToggleMask());
                Assert.AreEqual("mask_a", equipment.EquippedMaskItemId);
                bag.TryAdd(maskB, 1);

                int slotA = bag.FindItemSlot("mask_a");
                bag.RemoveAtSlot(slotA, 1);
                equipment.ReconcileWithInventory(bag);

                Assert.IsFalse(equipment.IsMasked);
                Assert.AreEqual(string.Empty, equipment.EquippedMaskItemId);
            }
            finally
            {
                Object.DestroyImmediate(maskA);
                Object.DestroyImmediate(maskB);
            }
        }

        [Test]
        public void Equipment_SelectingLockpickSlot_SetsIsLockpickActive()
        {
            var lockpick = MakeItem("item_lockpick", ItemCategory.Tool, maxStack: 1);
            var otherTool = MakeItem("item_fuelcan", ItemCategory.Tool, maxStack: 2);
            try
            {
                var bag = new InventoryBag(4);
                bag.TryAdd(lockpick, 1);
                bag.TryAdd(otherTool, 1);
                var equipment = new PlayerEquipmentState(bag);

                equipment.SelectHotbarSlot(0);
                Assert.IsTrue(equipment.IsLockpickActive);

                equipment.SelectHotbarSlot(1);
                Assert.IsFalse(equipment.IsLockpickActive);
            }
            finally
            {
                Object.DestroyImmediate(lockpick);
                Object.DestroyImmediate(otherTool);
            }
        }

        [Test]
        public void InventoryBag_RemoveAtSlotAndMoveOrSwapSlots_Work()
        {
            var water = MakeItem("water", ItemCategory.Drink, maxStack: 5);
            var food = MakeItem("pancho", ItemCategory.Food, maxStack: 5);
            try
            {
                var bag = new InventoryBag(3);
                bag.TryAdd(water, 3);
                bag.TryAdd(food, 1);
                Assert.AreEqual(0, bag.FindItemSlot("water"));
                Assert.AreEqual(1, bag.FindItemSlot("pancho"));
                Assert.AreEqual(-1, bag.FindItemSlot("missing"));

                Assert.AreEqual(1, bag.RemoveAtSlot(0, 1));
                Assert.AreEqual(2, bag.GetCount("water"));
                Assert.AreEqual(2, bag.RemoveAtSlot(0, 99));
                Assert.AreEqual(0, bag.GetCount("water"));
                Assert.AreEqual(0, bag.RemoveAtSlot(9, 1));

                Assert.IsTrue(bag.MoveOrSwapSlots(1, 2));
                Assert.AreEqual(2, bag.FindItemSlot("pancho"));
                Assert.AreEqual(0, bag.GetCount("water"));
            }
            finally
            {
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(food);
            }
        }
    }
}
