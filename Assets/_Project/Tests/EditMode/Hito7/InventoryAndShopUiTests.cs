using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Hito7
{
    public class InventoryAndShopUiTests
    {
        private sealed class FakeLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _data = new();
            public void Add(string loc, string tbl, string key, string val) => _data[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string val) => _data.TryGetValue((loc, tbl, key), out val);
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static FakeLookup BuildLocaleLookup()
        {
            var lookup = new FakeLookup();
            void Add(string key, string es) => lookup.Add("es", "UI_Strings", key, es);
            Add("inventory_empty", "(vacío)");
            Add("inventory_title", "INVENTARIO");
            Add("inventory_tent_title", "CARPA");
            Add("inventory_equipment", "EQUIPO");
            Add("inventory_use", "Usar");
            Add("inventory_drop", "Tirar");
            Add("inventory_move_to_tent", "Guardar en carpa");
            Add("inventory_take_from_tent", "Retirar");
            Add("inventory_deposit_cash", "Guardar $10");
            Add("inventory_withdraw_cash", "Retirar $10");
            Add("hud_weapon_active", "ARMA");
            Add("hud_mask_on", "MÁSCARA");
            Add("shop_title_almacen", "Almacén de Mala Fama");
            Add("shop_title_reducidor", "Kiosco Reducidor");
            Add("shop_money", "Dinero: ${0}");
            Add("shop_tab_buy", "COMPRAR");
            Add("shop_tab_sell", "VENDER");
            Add("shop_buy_button", "Comprar");
            Add("shop_sell_button", "Vender");
            Add("shop_sell_all", "Vender todo");
            Add("shop_feedback_bought", "Compraste {0} x{1}");
            Add("shop_feedback_no_money", "¡Sin plata!");
            Add("shop_feedback_bag_full", "¡Mochila llena!");
            Add("shop_feedback_sold", "Vendiste {0} x{1} (+${2})");
            Add("shop_feedback_cannot_sell", "Acá no compran eso");
            Add("shop_feedback_sold_all", "Vendiste todo lo robado (+${0})");
            Add("shop_dirty_warning", "Recargo por olor aplicado");
            Add("shop_discount_active", "Descuento activo");
            Add("shop_close", "Cerrar");
            return lookup;
        }

        [Test]
        public void HotbarHudView_ReflectsSlotCountsAndActiveSelection()
        {
            var lookup = BuildLocaleLookup();
            var locale = new LocaleService(lookup);
            var root = new GameObject("HotbarHud", typeof(RectTransform));
            var water = ScriptableObject.CreateInstance<ItemSO>();
            water.Id = "water";
            water.MaxStack = 5;
            var weapon = ScriptableObject.CreateInstance<WeaponSO>();
            weapon.Id = "stick";
            weapon.Category = ItemCategory.Weapon;
            weapon.MaxStack = 1;
            try
            {
                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(water, 2));
                Assert.IsTrue(bag.TryAdd(weapon, 1));
                var equipment = new PlayerEquipmentState(bag);
                var view = root.AddComponent<HotbarHudView>();
                view.SetLocaleService(locale);
                view.Refresh(bag, equipment);

                Assert.AreEqual(6, view.GetSlotLabel(0) != null ? 6 : 0);
                Assert.IsTrue(view.GetSlotLabel(0).text.Contains("water"));
                Assert.IsTrue(view.GetSlotLabel(0).text.Contains("x2"));
                Color normalColor = view.GetSlotBackground(0).color;

                Assert.IsTrue(bag.TryAdd(water, 1));
                Assert.IsTrue(view.GetSlotLabel(0).text.Contains("x3"), "InventoryChangedEvent debe refrescar cantidades");
                Assert.AreEqual(normalColor, view.GetSlotBackground(0).color);

                equipment.SelectHotbarSlot(0);
                Assert.AreEqual(HotbarHudView.SelectedSlotColor, view.GetSlotBackground(0).color);
                Assert.AreNotEqual(normalColor, view.GetSlotBackground(0).color);
                Assert.IsTrue(view.SelectedNameText.text.Contains("water"));

                equipment.SelectHotbarSlot(1);
                Assert.IsTrue(view.BadgeText.text.Contains("ARMA"));
                Assert.IsTrue(view.BadgeText.text.Contains("stick"));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(weapon);
            }
        }

        [Test]
        public void InventoryPanelUI_ToggleAndTentMode_TransfersItemsCleanly()
        {
            var lookup = BuildLocaleLookup();
            var locale = new LocaleService(lookup);
            var root = new GameObject("InventoryHud", typeof(RectTransform));
            var water = ScriptableObject.CreateInstance<ItemSO>();
            water.Id = "water";
            water.MaxStack = 5;
            try
            {
                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(water, 2));
                var equipment = new PlayerEquipmentState(bag);
                var stash = new TentStash();
                var wallet = new WalletSystem(50);
                var panel = root.AddComponent<InventoryPanelUI>();
                panel.Configure(bag, equipment, stash, wallet, locale);

                panel.Open(true);
                Assert.IsTrue(panel.IsOpen);
                Assert.IsTrue(panel.IsTentMode);
                Assert.AreEqual("CARPA", panel.TitleText.text);

                Assert.IsTrue(panel.MoveToTent(0));
                Assert.AreEqual(0, bag.GetCount("water"));
                Assert.AreEqual(2, stash.Items.GetCount("water"));

                int stashSlot = stash.Items.FindItemSlot("water");
                Assert.GreaterOrEqual(stashSlot, 0);
                Assert.IsTrue(panel.MoveFromTent(stashSlot));
                Assert.AreEqual(2, bag.GetCount("water"));
                Assert.AreEqual(0, stash.Items.GetCount("water"));

                Assert.IsTrue(panel.DepositCash(10));
                Assert.AreEqual(40, wallet.Balance);
                Assert.AreEqual(10, stash.StoredCash);
                Assert.IsTrue(panel.WithdrawCash(10));
                Assert.AreEqual(50, wallet.Balance);
                Assert.AreEqual(0, stash.StoredCash);

                panel.Open(false);
                Assert.IsFalse(panel.IsTentMode);
                Assert.AreEqual("INVENTARIO", panel.TitleText.text);
                panel.Close();
                Assert.IsFalse(panel.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(water);
            }
        }

        [Test]
        public void ShopPanelUI_DisplaysCatalogAndExecutesBuySell()
        {
            var lookup = BuildLocaleLookup();
            var locale = new LocaleService(lookup);
            var root = new GameObject("ShopHud", typeof(RectTransform));
            var normalSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            normalSo.ShopId = "almacen_mala_fama";
            normalSo.AcceptsStolenGoods = false;
            var water = ScriptableObject.CreateInstance<ItemSO>();
            water.Id = "water";
            water.Price = 15;
            water.MaxStack = 2;
            normalSo.Items = new[] { water };
            var fenceSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            fenceSo.ShopId = "kiosco_reducidor";
            fenceSo.AcceptsStolenGoods = true;
            fenceSo.SellPriceMultiplier = 1f;
            fenceSo.Items = new ItemSO[0];
            var radio = ScriptableObject.CreateInstance<ItemSO>();
            radio.Id = "radio";
            radio.Price = 100;
            radio.SellValue = 60;
            radio.IsStolenGoods = true;
            radio.MaxStack = 1;
            var watch = ScriptableObject.CreateInstance<ItemSO>();
            watch.Id = "watch";
            watch.Price = 70;
            watch.SellValue = 40;
            watch.IsStolenGoods = true;
            watch.MaxStack = 1;
            var normalShopGo = new GameObject("NormalShop");
            var fenceShopGo = new GameObject("FenceShop");
            try
            {
                var normalShop = normalShopGo.AddComponent<ShopInteractable>();
                normalShop.Configure(normalSo);
                var fenceShop = fenceShopGo.AddComponent<ShopInteractable>();
                fenceShop.Configure(fenceSo);

                var panel = root.AddComponent<ShopPanelUI>();
                panel.SetLocaleService(locale);

                var bag = new InventoryBag(4);
                var wallet = new WalletSystem(30);
                panel.Open(normalShop, wallet, bag, false);
                Assert.IsTrue(panel.IsOpen);
                Assert.IsTrue(panel.IsBuyTabActive);
                Assert.AreEqual("Almacén de Mala Fama", panel.TitleText.text);
                Assert.AreEqual("Dinero: $30", panel.MoneyText.text);
                Assert.AreEqual(1, panel.BuyRowLabels.Count);
                Assert.IsTrue(panel.BuyRowLabels[0].Contains("water"));
                Assert.IsTrue(panel.BuyRowLabels[0].Contains("15"));

                Assert.IsTrue(panel.BuyAt(0));
                Assert.AreEqual(1, bag.GetCount("water"));
                Assert.AreEqual(15, wallet.Balance);
                Assert.AreEqual("Dinero: $15", panel.MoneyText.text);
                Assert.IsTrue(panel.FeedbackText.text.Contains("Compraste"));

                Assert.IsTrue(panel.BuyAt(0));
                Assert.AreEqual(2, bag.GetCount("water"));
                Assert.AreEqual(0, wallet.Balance);
                Assert.IsFalse(panel.BuyAt(0));
                Assert.AreEqual(2, bag.GetCount("water"));
                Assert.IsTrue(panel.FeedbackText.text.Contains("Sin plata"));

                var fenceBag = new InventoryBag(4);
                Assert.IsTrue(fenceBag.TryAdd(radio, 1));
                var fenceWallet = new WalletSystem(0);
                panel.Open(fenceShop, fenceWallet, fenceBag, false);
                panel.ShowSellTab();
                Assert.IsFalse(panel.IsBuyTabActive);
                Assert.AreEqual("Kiosco Reducidor", panel.TitleText.text);
                Assert.AreEqual(1, panel.SellRowLabels.Count);
                Assert.IsTrue(panel.SellRowLabels[0].Contains("radio"));
                Assert.IsTrue(panel.SellRowLabels[0].Contains("60"));

                Assert.IsTrue(panel.SellAt(0));
                Assert.AreEqual(0, fenceBag.GetCount("radio"));
                Assert.AreEqual(60, fenceWallet.Balance);
                Assert.AreEqual("Dinero: $60", panel.MoneyText.text);
                Assert.IsTrue(panel.FeedbackText.text.Contains("Vendiste"));

                Assert.IsTrue(fenceBag.TryAdd(watch, 1));
                Assert.AreEqual(1, panel.SellAllStolen());
                Assert.AreEqual(100, fenceWallet.Balance);
                Assert.IsTrue(panel.FeedbackText.text.Contains("robado"));
                panel.Close();
                Assert.IsFalse(panel.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(normalShopGo);
                Object.DestroyImmediate(fenceShopGo);
                Object.DestroyImmediate(normalSo);
                Object.DestroyImmediate(fenceSo);
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(radio);
                Object.DestroyImmediate(watch);
            }
        }

        [Test]
        public void ShopPanelUI_RefreshesOnExternalInventoryAndMoneyEvents()
        {
            var lookup = BuildLocaleLookup();
            var locale = new LocaleService(lookup);
            var root = new GameObject("ShopHudEvents", typeof(RectTransform));
            var so = ScriptableObject.CreateInstance<ShopInventorySO>();
            so.ShopId = "kiosco_reducidor";
            so.AcceptsStolenGoods = true;
            so.SellPriceMultiplier = 1f;
            var watch = ScriptableObject.CreateInstance<ItemSO>();
            watch.Id = "watch";
            watch.SellValue = 40;
            watch.MaxStack = 1;
            var shopGo = new GameObject("FenceShopEvents");
            try
            {
                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(so);
                var bag = new InventoryBag(4);
                var wallet = new WalletSystem(20);
                var panel = root.AddComponent<ShopPanelUI>();
                panel.SetLocaleService(locale);
                panel.Open(shop, wallet, bag, false);
                panel.ShowSellTab();

                Assert.IsTrue(bag.TryAdd(watch, 1));
                Assert.AreEqual(1, panel.SellRowLabels.Count);
                Assert.IsTrue(panel.SellRowLabels[0].Contains("watch"));

                wallet.AddMoney(5, TransactionSource.FenceSale);
                Assert.AreEqual("Dinero: $25", panel.MoneyText.text);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(shopGo);
                Object.DestroyImmediate(so);
                Object.DestroyImmediate(watch);
            }
        }

        [Test]
        public void Hito7InputActionsAndLocalizationKeys_Exist()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(asset);
            var onFoot = asset.FindActionMap("OnFoot", false);
            Assert.IsNotNull(onFoot);
            Assert.IsNotNull(onFoot.FindAction("ToggleInventory", false));
            Assert.IsNotNull(onFoot.FindAction("ToggleMask", false));
            Assert.IsNotNull(onFoot.FindAction("HotbarScroll", false));
            Assert.IsNotNull(asset.FindActionMap("OverlayUI", false));
            Assert.IsNotNull(asset.FindActionMap("LockpickMinigame", false));

            var col = LocalizationEditorSettings.GetStringTableCollection("UI_Strings");
            Assert.IsNotNull(col);
            var es = col.GetTable(new LocaleIdentifier("es")) as StringTable;
            var en = col.GetTable(new LocaleIdentifier("en")) as StringTable;
            Assert.IsNotNull(es);
            Assert.IsNotNull(en);
            string[] keys =
            {
                "indicator_park", "indicator_park_valet", "hud_weapon_active", "hud_mask_on",
                "inventory_title", "inventory_tent_title", "inventory_equipment",
                "inventory_move_to_tent", "inventory_take_from_tent",
                "shop_tab_buy", "shop_tab_sell", "shop_buy_button", "shop_sell_button",
                "shop_feedback_bought", "shop_feedback_no_money", "shop_feedback_bag_full",
                "shop_feedback_sold", "shop_feedback_cannot_sell", "shop_feedback_sold_all",
                "shop_title_reducidor", "toast_item_sold"
            };
            foreach (var key in keys)
            {
                Assert.IsNotNull(es.GetEntry(key), $"Missing es UI_Strings.{key}");
                Assert.IsNotNull(en.GetEntry(key), $"Missing en UI_Strings.{key}");
            }
        }
    }
}
