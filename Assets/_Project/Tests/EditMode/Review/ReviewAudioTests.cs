using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Audio;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Review
{
    public class ReviewAudioTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown() => EventBus.ClearAll();

        [Test]
        public void Router_ClassifiesWorldCuesAs3DAndUiCuesAs2D()
        {
            Assert.IsTrue(AudioCueRouter.IsWorldCue(SfxCueId.CarHorn));
            Assert.IsTrue(AudioCueRouter.IsWorldCue(SfxCueId.CarCrash));
            Assert.IsTrue(AudioCueRouter.IsWorldCue(SfxCueId.Scrape));
            Assert.IsTrue(AudioCueRouter.IsWorldCue(SfxCueId.BottleOpen));
            Assert.IsFalse(AudioCueRouter.IsWorldCue(SfxCueId.Coin));
            Assert.IsFalse(AudioCueRouter.IsWorldCue(SfxCueId.CashRegister));
            Assert.IsFalse(AudioCueRouter.IsWorldCue(SfxCueId.LevelUp));
            Assert.IsFalse(AudioCueRouter.IsWorldCue(SfxCueId.None));
        }

        [Test]
        public void AudioManager_MoneyAndParkingPayout_PlaySingleMoneyCue()
        {
            var go = new GameObject("ReviewAudioManager");
            try
            {
                var manager = go.AddComponent<AudioManager>();
                manager.Configure();

                EventBus.Publish(new MoneyChangedEvent(100, 75, TransactionSource.ParkingTip));
                Assert.AreEqual(SfxCueId.CashRegister, manager.LastPlayedCue);
                int afterMoney = manager.PlayedCueCount;

                EventBus.Publish(new ParkingCompletedEvent("z", ParkingGrade.Good, 75, 10, false));
                Assert.AreEqual(afterMoney, manager.PlayedCueCount, "ParkingCompleted no debe repetir el sonido de cobro.");
                Assert.AreEqual(SfxCueId.CashRegister, manager.LastPlayedCue);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ShopInteractable_TryBuyItem_PublishesSuccessAndFailureCues()
        {
            var shopGo = new GameObject("ReviewShop");
            var shopSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            var water = ScriptableObject.CreateInstance<ItemSO>();
            var cues = new List<SfxCueId>();
            void OnSfx(PlaySfxEvent evt) => cues.Add(evt.CueId);
            try
            {
                water.Id = "water"; water.Price = 15; water.MaxStack = 1;
                shopSo.ShopId = "almacen_mala_fama";
                shopSo.Items = new[] { water };
                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(shopSo);
                var wallet = new WalletSystem(20);
                var bag = new InventoryBag(1);
                EventBus.Subscribe<PlaySfxEvent>(OnSfx);

                Assert.IsTrue(shop.TryBuyItem(water, wallet, bag));
                Assert.Contains(SfxCueId.CashRegister, cues);

                cues.Clear();
                Assert.IsFalse(shop.TryBuyItem(water, wallet, bag));
                Assert.Greater(cues.Count, 0);

                EventBus.Unsubscribe<PlaySfxEvent>(OnSfx);
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
                Object.DestroyImmediate(shopSo);
                Object.DestroyImmediate(water);
            }
        }

        [Test]
        public void SurvivalRuntime_ConsumingAlcohol_PublishesBottleOpen()
        {
            var playerGo = new GameObject("ReviewPlayer");
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var beer = ScriptableObject.CreateInstance<ConsumableItemSO>();
            var cues = new List<SfxCueId>();
            void OnSfx(PlaySfxEvent evt) => cues.Add(evt.CueId);
            try
            {
                beer.Id = "cheap_beer";
                beer.Category = ItemCategory.Drink;
                beer.AddictionAxis = AddictionAxis.Alcohol;
                beer.MaxStack = 5;
                var runtime = playerGo.AddComponent<SurvivalRuntime>();
                runtime.ConfigureRuntime(cfg, null, null);
                Assert.IsTrue(runtime.Inventory.TryAdd(beer, 1));
                EventBus.Subscribe<PlaySfxEvent>(OnSfx);

                Assert.IsTrue(runtime.UseHotbarSlot(0));
                Assert.Contains(SfxCueId.BottleOpen, cues);
                EventBus.Unsubscribe<PlaySfxEvent>(OnSfx);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(beer);
            }
        }
    }
}
