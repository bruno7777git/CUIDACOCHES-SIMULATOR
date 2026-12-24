using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Hito10
{
    public class InventoryExpansionTests
    {
        [Test]
        public void InventoryBag_ExpandTo_KeepsSameReferenceAndExistingItems()
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = "item_expand_test";
            item.MaxStack = 1;
            var bag = new InventoryBag(6);
            try
            {
                Assert.IsTrue(bag.TryAdd(item, 1));
                bag.ExpandTo(10);
                Assert.AreEqual(10, bag.TotalSlots);
                Assert.AreEqual(10, bag.Slots.Count);
                Assert.AreEqual(1, bag.GetCount("item_expand_test"));
                Assert.IsNull(bag.Slots[8].Item);
            }
            finally
            {
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void SurvivalRuntime_EnsureInventorySlots_KeepsSameInventoryReference()
        {
            var go = new GameObject("InventoryExpansionRuntimeTest");
            try
            {
                var survival = go.AddComponent<SurvivalRuntime>();
                survival.ConfigureRuntime(null, null, null);
                var original = survival.Inventory;
                Assert.AreEqual(6, original.TotalSlots);

                survival.EnsureInventorySlots(25);

                Assert.AreSame(original, survival.Inventory, "Los HUD y paneles guardan la referencia original de la mochila");
                Assert.AreEqual(25, survival.Inventory.TotalSlots);
                Assert.AreSame(survival.Inventory, survival.Equipment.Bag);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
