using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Hito7
{
    public class StreetIndicatorsAndSignsTests
    {
        [Test]
        public void CarParkingIndicator_VisibleOnlyWhenApproachingOrWaiting_AndNotAtTrafficLight()
        {
            var go = new GameObject("IndicatorTest");
            try
            {
                var indicator = go.AddComponent<CarParkingIndicator>();
                Assert.IsTrue(indicator.ShouldShow(CarState.Approaching, false));
                Assert.IsTrue(indicator.ShouldShow(CarState.WaitingForSpot, false));
                Assert.IsFalse(indicator.ShouldShow(CarState.Parked, false));
                Assert.IsFalse(indicator.ShouldShow(CarState.Leaving, false));
                Assert.IsFalse(indicator.ShouldShow(CarState.AutoParking, false));
                Assert.IsFalse(indicator.ShouldShow(CarState.ValetActive, false));
                Assert.IsFalse(indicator.ShouldShow(CarState.Aligning, false));
                Assert.IsFalse(indicator.ShouldShow(CarState.Approaching, true));
                Assert.IsFalse(indicator.ShouldShow(CarState.WaitingForSpot, true));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CarParkingIndicator_DistinguishesValetOffer()
        {
            var go = new GameObject("IndicatorTest");
            try
            {
                var indicator = go.AddComponent<CarParkingIndicator>();
                Assert.AreEqual("indicator_park_valet", indicator.ResolveLabelKey(true));
                Assert.AreEqual("indicator_park", indicator.ResolveLabelKey(false));
                Assert.AreNotEqual(indicator.ResolveLabelKey(true), indicator.ResolveLabelKey(false));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StreetSignBoard_FacingCheckDetectsReversedTextMesh()
        {
            var go = new GameObject("Sign_Test");
            try
            {
                go.transform.rotation = Quaternion.identity;
                Vector3 viewer = new Vector3(0f, 0f, 5f);
                Assert.IsFalse(StreetSignBoard.IsFacingTarget(go.transform, viewer));

                go.transform.Rotate(0f, 180f, 0f, Space.World);
                Assert.IsTrue(StreetSignBoard.IsFacingTarget(go.transform, viewer));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Hito7Contracts_NewEnumsEventsAndFieldsExist()
        {
            Assert.AreEqual(TransactionSource.FenceSale, TransactionSource.FenceSale);
            Assert.AreEqual(ItemCategory.StolenLoot, ItemCategory.StolenLoot);
            Assert.AreEqual(ItemCategory.Tool, ItemCategory.Tool);

            var hotbar = new HotbarSelectionChangedEvent(2, "lockpick");
            Assert.AreEqual(2, hotbar.SelectedSlotIndex);
            Assert.AreEqual("lockpick", hotbar.ItemId);

            var equip = new EquipmentChangedEvent(GearSlot.FaceMask, "mask", true);
            Assert.AreEqual(GearSlot.FaceMask, equip.Slot);
            Assert.AreEqual("mask", equip.ItemId);
            Assert.IsTrue(equip.Equipped);

            var sold = new ItemSoldEvent("kiosco_reducidor", "radio", 1, 60);
            Assert.AreEqual("kiosco_reducidor", sold.ShopId);
            Assert.AreEqual("radio", sold.ItemId);
            Assert.AreEqual(1, sold.Quantity);
            Assert.AreEqual(60, sold.TotalRevenue);

            var item = ScriptableObject.CreateInstance<ItemSO>();
            var shop = ScriptableObject.CreateInstance<ShopInventorySO>();
            try
            {
                item.SellValue = 40;
                item.IsStolenGoods = true;
                item.WeaponDamage = 12f;
                item.WeaponRange = 2.4f;
                item.DescriptionKey = "item_desc_radio";
                shop.AcceptsStolenGoods = true;
                shop.SellPriceMultiplier = 0.5f;

                Assert.AreEqual(40, item.SellValue);
                Assert.IsTrue(item.IsStolenGoods);
                Assert.AreEqual(12f, item.WeaponDamage, 0.001f);
                Assert.AreEqual(2.4f, item.WeaponRange, 0.001f);
                Assert.AreEqual("item_desc_radio", item.DescriptionKey);
                Assert.IsTrue(shop.AcceptsStolenGoods);
                Assert.AreEqual(0.5f, shop.SellPriceMultiplier, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(item);
                Object.DestroyImmediate(shop);
            }
        }
    }
}
