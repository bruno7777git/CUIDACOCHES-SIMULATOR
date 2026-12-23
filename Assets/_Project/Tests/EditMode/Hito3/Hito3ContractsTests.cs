using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;

namespace Cuidacoches.Tests.EditMode.Hito3
{
    public class Hito3ContractsTests
    {
        [Test]
        public void EnumsAndEvents_IncludePhase2FaceMaskHookAndSurvivalEvents()
        {
            Assert.AreEqual(GearSlot.FaceMask, GearSlot.FaceMask);
            Assert.AreEqual(AddictionAxis.Nicotine, AddictionAxis.Nicotine);
            Assert.AreEqual(NeedType.Bladder, NeedType.Bladder);
            Assert.AreEqual(TentState.Pitched, TentState.Pitched);

            var survEvt = new SurvivalUpdatedEvent(100f, 90f, 80f, 70f, 60f, 20f, 15f, 30f);
            Assert.AreEqual(20f, survEvt.Bladder);

            var excEvt = new ExcretionPerformedEvent(isPoop: true, UnityEngine.Vector3.zero, inPublicView: true);
            Assert.IsTrue(excEvt.IsPoop);

            var sleepEvt = new PlayerSleptEvent(dayNumber: 2, energyRecovered: 100f, usedCardboard: false);
            Assert.AreEqual(2, sleepEvt.DayNumber);

            var shopEvt = new ShopToggledEvent(true, "almacen_mala_fama");
            Assert.IsTrue(shopEvt.IsOpen);
        }

        [Test]
        public void InputActions_ContainPeePoopAndHotbarBindings()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(asset);
            var onFoot = asset.FindActionMap("OnFoot", false);
            Assert.IsNotNull(onFoot);

            Assert.IsNotNull(onFoot.FindAction("Pee", false));
            Assert.IsNotNull(onFoot.FindAction("Poop", false));
            for (int i = 1; i <= 6; i++)
            {
                Assert.IsNotNull(onFoot.FindAction($"Hotbar{i}", false), $"Missing Hotbar{i}");
            }
        }

        [Test]
        public void LocalizationTables_ContainItemsAndSurvivalKeysInSpanishAndEnglish()
        {
            var expected = new Dictionary<string, string[]>
            {
                ["UI_Strings"] = new[]
                {
                    "prompt_pick_scavenge", "prompt_open_shop", "prompt_sleep_tent",
                    "prompt_sleep_cardboard", "prompt_close_shop", "toast_pee_done",
                    "toast_poop_done", "toast_accident", "toast_withdrawal",
                    "toast_hangover", "toast_slept_tent", "toast_slept_cardboard",
                    "shop_title_almacen", "shop_buy", "hud_stash"
                },
                ["Items_Strings"] = new[]
                {
                    "item_water", "item_cheap_hotdog", "item_old_empanada",
                    "item_box_wine", "item_cheap_beer", "item_loose_cig",
                    "item_cig_butt", "item_half_bottle", "item_stimulant",
                    "item_joint", "item_fuel_can", "item_coat"
                }
            };

            foreach (var kv in expected)
            {
                var col = LocalizationEditorSettings.GetStringTableCollection(kv.Key);
                Assert.IsNotNull(col, $"Missing collection {kv.Key}");
                var es = col.GetTable(new LocaleIdentifier("es")) as StringTable;
                var en = col.GetTable(new LocaleIdentifier("en")) as StringTable;
                Assert.IsNotNull(es);
                Assert.IsNotNull(en);
                foreach (var key in kv.Value)
                {
                    Assert.IsNotNull(es.GetEntry(key), $"Missing es {kv.Key}.{key}");
                    Assert.IsNotNull(en.GetEntry(key), $"Missing en {kv.Key}.{key}");
                }
            }
        }

        [Test]
        public void SurvivalConfig_AndShopInventoryAssets_ExistAndMatchSpec()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<SurvivalConfigSO>("Assets/_Project/ScriptableObjects/Survival/SurvivalConfig.asset");
            Assert.IsNotNull(cfg);
            Assert.AreEqual(1f, cfg.InitialNicotineAddiction, 0.001f);
            Assert.AreEqual(1f, cfg.InitialAlcoholAddiction, 0.001f);
            Assert.AreEqual(0f, cfg.InitialSubstancesAddiction, 0.001f);

            var shop = AssetDatabase.LoadAssetAtPath<ShopInventorySO>("Assets/_Project/ScriptableObjects/Shops/Shop_Almacen.asset");
            Assert.IsNotNull(shop);
            Assert.GreaterOrEqual(shop.Items.Length, 7);

            var stim = AssetDatabase.LoadAssetAtPath<ConsumableItemSO>("Assets/_Project/ScriptableObjects/Items/Item_Stimulant.asset");
            Assert.IsNotNull(stim);
            Assert.IsTrue(stim.IsIllegal);
            Assert.AreEqual(AddictionAxis.Substances, stim.AddictionAxis);
        }
    }
}
