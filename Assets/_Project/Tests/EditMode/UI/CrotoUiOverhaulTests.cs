using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.UI
{
    public class CrotoUiOverhaulTests
    {
        private sealed class FakeLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _data = new();
            public void Add(string loc, string tbl, string key, string val) => _data[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string val) => _data.TryGetValue((loc, tbl, key), out val);
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static LocaleService CreateLocale()
        {
            var lookup = new FakeLookup();
            lookup.Add("es", "UI_Strings", "inventory_empty", "(vacío)");
            lookup.Add("es", "UI_Strings", "inventory_title", "INVENTARIO");
            lookup.Add("es", "UI_Strings", "inventory_tent_title", "CARPA");
            lookup.Add("es", "UI_Strings", "inventory_equipment", "EQUIPO");
            lookup.Add("es", "UI_Strings", "hud_weapon_active", "ARMA");
            lookup.Add("es", "UI_Strings", "hud_mask_on", "MÁSCARA");
            return new LocaleService(lookup);
        }

        [Test]
        public void ProceduralUiSprites_GeneratesAndCachesAllCrotoSprites()
        {
            var slotFrame = ProceduralUiSprites.GetSlotFrameSprite();
            var barFrame = ProceduralUiSprites.GetBarFrameSprite();
            var barFill = ProceduralUiSprites.GetBarFillSprite();
            var heart = ProceduralUiSprites.GetHeartIcon();
            var bolt = ProceduralUiSprites.GetBoltIcon();

            Assert.IsNotNull(slotFrame);
            Assert.IsNotNull(barFrame);
            Assert.IsNotNull(barFill);
            Assert.IsNotNull(heart);
            Assert.IsNotNull(bolt);

            Assert.AreSame(slotFrame, ProceduralUiSprites.GetSlotFrameSprite());
            Assert.AreSame(heart, ProceduralUiSprites.GetHeartIcon());
            Assert.AreSame(bolt, ProceduralUiSprites.GetBoltIcon());
            Assert.AreEqual(32, heart.texture.width);
            Assert.AreEqual(32, heart.texture.height);
            Assert.AreEqual(32, bolt.texture.width);
            Assert.AreEqual(32, bolt.texture.height);

            string[] categories = { "consumable", "weapon", "mask", "lockpick", "loot", "gear", "misc" };
            foreach (string cat in categories)
            {
                var icon = ProceduralUiSprites.GetItemCategoryIcon(cat);
                Assert.IsNotNull(icon, $"Missing procedural icon for {cat}");
                Assert.AreEqual(32, icon.texture.width, $"Unexpected width for {cat}");
                Assert.AreEqual(32, icon.texture.height, $"Unexpected height for {cat}");
                Assert.AreSame(icon, ProceduralUiSprites.GetItemCategoryIcon(cat));
            }
        }

        [Test]
        public void InventoryPanelUI_BuildsSquareSlotGrids_SelectionAndTentActionsWork()
        {
            var locale = CreateLocale();
            var root = new GameObject("InvRoot", typeof(RectTransform));
            var water = ScriptableObject.CreateInstance<ConsumableItemSO>();
            water.Id = "agua_botella";
            water.Category = ItemCategory.Drink;
            water.MaxStack = 5;
            var stolenRadio = ScriptableObject.CreateInstance<ItemSO>();
            stolenRadio.Id = "radio_robada";
            stolenRadio.Category = ItemCategory.StolenLoot;
            stolenRadio.IsStolenGoods = true;
            stolenRadio.MaxStack = 1;

            try
            {
                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(water, 3));
                Assert.IsTrue(bag.TryAdd(stolenRadio, 1));
                var equip = new PlayerEquipmentState(bag);
                var stash = new TentStash();
                var wallet = new WalletSystem(100);

                var panel = root.AddComponent<InventoryPanelUI>();
                panel.Configure(bag, equip, stash, wallet, locale);
                panel.Open(true);

                Assert.IsTrue(panel.IsOpen);
                Assert.IsTrue(panel.IsTentMode);
                Assert.IsNotNull(panel.BagGridRoot);
                var grid = panel.BagGridRoot.GetComponent<GridLayoutGroup>();
                Assert.IsNotNull(grid);
                Assert.AreEqual(GridLayoutGroup.Constraint.FixedColumnCount, grid.constraint);
                Assert.AreEqual(4, grid.constraintCount);
                Assert.AreEqual(new Vector2(78f, 78f), grid.cellSize);
                Assert.AreEqual(new Vector2(8f, 8f), grid.spacing);
                Assert.AreEqual(6, panel.BagSlotCount);
                Assert.IsNotNull(panel.StashGridRoot);
                Assert.IsNotNull(panel.StashGridRoot.GetComponent<GridLayoutGroup>());

                // Auto-selects first occupied slot
                Assert.AreEqual(0, panel.SelectedBagSlotIndex);
                Assert.IsTrue(panel.DetailNameText.text.Contains("agua_botella"));

                // Select stolen slot
                panel.SelectBagSlot(1);
                Assert.AreEqual(1, panel.SelectedBagSlotIndex);
                Assert.IsTrue(panel.DetailNameText.text.Contains("radio_robada"));
                Assert.IsTrue(panel.DetailMetaText.text.Contains("ROBADO"));

                // Move to tent & select stash slot
                Assert.IsTrue(panel.MoveToTent(1));
                Assert.AreEqual(0, bag.GetCount("radio_robada"));
                Assert.AreEqual(1, stash.Items.GetCount("radio_robada"));

                int stashIdx = stash.Items.FindItemSlot("radio_robada");
                Assert.GreaterOrEqual(stashIdx, 0);
                panel.SelectStashSlot(stashIdx);
                Assert.AreEqual(stashIdx, panel.SelectedStashSlotIndex);
                Assert.IsTrue(panel.DetailMetaText.text.Contains("CARPA"));

                Assert.IsTrue(panel.MoveFromTent(stashIdx));
                Assert.AreEqual(1, bag.GetCount("radio_robada"));

                panel.Close();
                Assert.IsFalse(panel.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(stolenRadio);
            }
        }

        [Test]
        public void HotbarHudView_ShowsSixSquareCardsWithIconsScaleAndStolenBorder()
        {
            var locale = CreateLocale();
            var root = new GameObject("HotbarRootObj", typeof(RectTransform));
            var water = ScriptableObject.CreateInstance<ConsumableItemSO>();
            water.Id = "agua";
            water.Category = ItemCategory.Drink;
            water.MaxStack = 5;
            var stolen = ScriptableObject.CreateInstance<WeaponSO>();
            stolen.Id = "fierro_robado";
            stolen.Category = ItemCategory.Weapon;
            stolen.IsStolenGoods = true;
            stolen.MaxStack = 1;

            try
            {
                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(water, 2));
                Assert.IsTrue(bag.TryAdd(stolen, 1));
                var equip = new PlayerEquipmentState(bag);
                var view = root.AddComponent<HotbarHudView>();
                view.SetLocaleService(locale);
                view.Refresh(bag, equip);

                Assert.IsTrue(view.IsBuilt);
                for (int i = 0; i < 6; i++)
                {
                    Assert.IsNotNull(view.GetSlotRect(i));
                    Assert.AreEqual(new Vector2(74f, 74f), view.GetSlotRect(i).sizeDelta);
                    Assert.AreEqual((i + 1).ToString(), view.GetSlotKeyBadge(i).text);
                }

                Assert.IsTrue(view.GetSlotIcon(0).enabled);
                Assert.IsNotNull(view.GetSlotIcon(0).sprite);
                Assert.AreEqual(HotbarHudView.StolenSlotColor, view.GetSlotBackground(1).color);
                Assert.AreEqual(Vector3.one, view.GetSlotRect(0).localScale);

                equip.SelectHotbarSlot(0);
                Assert.AreEqual(HotbarHudView.SelectedSlotColor, view.GetSlotBackground(0).color);
                Assert.That(view.GetSlotRect(0).localScale.x, Is.EqualTo(1.06f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(stolen);
            }
        }

        [Test]
        public void MinimalHudAndVitalsStyler_StyleBarsAndUpdateNumericReadoutsAndCriticalState()
        {
            var root = new GameObject("HudRoot", typeof(RectTransform));
            var hpContainer = new GameObject("HpBarContainer", typeof(RectTransform), typeof(Image));
            hpContainer.transform.SetParent(root.transform, false);
            var hpFill = new GameObject("HpFill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            hpFill.transform.SetParent(hpContainer.transform, false);

            var stContainer = new GameObject("StBarContainer", typeof(RectTransform), typeof(Image));
            stContainer.transform.SetParent(root.transform, false);
            var stFill = new GameObject("StFill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            stFill.transform.SetParent(stContainer.transform, false);

            MinimalHudController hud = null;
            try
            {
                hud = root.AddComponent<MinimalHudController>();
                hud.BindCrotoVisuals(hpFill, stFill, null, null, null, null, null, null, null);
                typeof(MinimalHudController).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(hud, null);

                Assert.IsNotNull(hud.HpValueText);
                Assert.IsNotNull(hud.StValueText);
                Assert.AreEqual(ProceduralUiSprites.GetBarFillSprite(), hpFill.sprite);
                Assert.AreEqual(ProceduralUiSprites.GetBarFillSprite(), stFill.sprite);
                Assert.AreEqual(ProceduralUiSprites.GetBarFrameSprite(), hpContainer.GetComponent<Image>().sprite);

                var styler = root.GetComponent<VitalsHudStyler>();
                Assert.IsNotNull(styler);
                Assert.AreEqual(ProceduralUiSprites.GetHeartIcon(), styler.HpIconImage.sprite);
                Assert.AreEqual(ProceduralUiSprites.GetBoltIcon(), styler.StIconImage.sprite);

                EventBus.Publish(new SurvivalUpdatedEvent(85f, 60f, 90f, 80f, 75f, 20f, 15f, 0f));
                Assert.That(hpFill.fillAmount, Is.EqualTo(0.85f).Within(0.01f));
                Assert.That(stFill.fillAmount, Is.EqualTo(0.60f).Within(0.01f));
                Assert.AreEqual("HP 85/100", hud.HpValueText.text);
                Assert.AreEqual("ST 60/100", hud.StValueText.text);

                // Critical thresholds (< 30% HP, < 25% ST)
                EventBus.Publish(new SurvivalUpdatedEvent(20f, 15f, 50f, 50f, 50f, 20f, 15f, 0f));
                Assert.That(hpFill.fillAmount, Is.EqualTo(0.20f).Within(0.01f));
                Assert.That(stFill.fillAmount, Is.EqualTo(0.15f).Within(0.01f));
                Assert.AreEqual("HP 20/100", hud.HpValueText.text);
                Assert.AreEqual("ST 15/100", hud.StValueText.text);
                Assert.Greater(hpFill.color.r, hpFill.color.g, "Low HP bar should turn red");
                Assert.Greater(stFill.color.r, stFill.color.b, "Low ST bar should turn red");
            }
            finally
            {
                if (hud != null)
                    typeof(MinimalHudController).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(hud, null);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VitalsHudStyler_SupportsRealTwoLevelTrackHierarchyWithoutClippingOrDuplicateLabel()
        {
            var root = new GameObject("HudRoot", typeof(RectTransform));
            var bar = new GameObject("Croto_Bar_HP", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(root.transform, false);
            var barRt = bar.GetComponent<RectTransform>();
            barRt.sizeDelta = new Vector2(200f, 22f);
            barRt.localRotation = Quaternion.Euler(0f, 0f, -2f);

            var legacyLabel = new GameObject("Label", typeof(RectTransform), typeof(Text));
            legacyLabel.transform.SetParent(bar.transform, false);
            legacyLabel.GetComponent<Text>().text = "HP";

            var track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(bar.transform, false);
            var trackRt = track.GetComponent<RectTransform>();
            trackRt.sizeDelta = new Vector2(154f, 14f);

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.transform.SetParent(track.transform, false);

            MinimalHudController hud = null;
            try
            {
                hud = root.AddComponent<MinimalHudController>();
                hud.BindCrotoVisuals(fill, null, null, null, null, null, null, null, null);
                typeof(MinimalHudController).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(hud, null);

                // Legacy Label hidden and bar straightened
                Assert.IsFalse(legacyLabel.activeSelf, "Legacy Label should be hidden to avoid duplicate HP text");
                Assert.AreEqual(Quaternion.identity, bar.transform.localRotation);
                Assert.AreEqual(ProceduralUiSprites.GetBarFrameSprite(), bar.GetComponent<Image>().sprite);
                Assert.AreEqual(VitalsHudStyler.PanelSlateColor, bar.GetComponent<Image>().color);
                Assert.GreaterOrEqual(barRt.sizeDelta.y, 42f, "Bar frame height must exceed 9-slice vertical borders (24px)");

                // Track adjusted and styled
                Assert.AreEqual(new Vector2(34f, 0f), trackRt.anchoredPosition);
                Assert.AreEqual(new Vector2(180f, 22f), trackRt.sizeDelta);
                Assert.AreEqual(ProceduralUiSprites.GetRoundedRect(10), track.GetComponent<Image>().sprite);
                Assert.AreEqual(VitalsHudStyler.BarTrackColor, track.GetComponent<Image>().color);

                // Icon on frameTransform (left of Track)
                var icon = bar.transform.Find("CrotoIcon_HP");
                Assert.IsNotNull(icon, "CrotoIcon_HP should live on Croto_Bar_HP");
                var iconRt = icon.GetComponent<RectTransform>();
                Assert.AreEqual(new Vector2(8f, 0f), iconRt.anchoredPosition);
                Assert.AreEqual(new Vector2(20f, 20f), iconRt.sizeDelta);
                Assert.Greater(icon.GetSiblingIndex(), track.transform.GetSiblingIndex());

                // Value label inside Track above Fill
                var value = track.transform.Find("CrotoValue_HP");
                Assert.IsNotNull(value, "CrotoValue_HP should live inside Track");
                var valueRt = value.GetComponent<RectTransform>();
                Assert.AreEqual(new Vector2(6f, 0f), valueRt.offsetMin);
                Assert.AreEqual(new Vector2(-6f, 0f), valueRt.offsetMax);
                var valueText = value.GetComponent<Text>();
                Assert.AreEqual(11, valueText.fontSize);
                Assert.AreEqual(VerticalWrapMode.Overflow, valueText.verticalOverflow);
                Assert.Greater(value.GetSiblingIndex(), fill.transform.GetSiblingIndex());

                EventBus.Publish(new SurvivalUpdatedEvent(72f, 50f, 80f, 80f, 50f, 10f, 10f, 0f));
                Assert.AreEqual("HP 72/100", valueText.text);
                Assert.That(fill.fillAmount, Is.EqualTo(0.72f).Within(0.01f));
            }
            finally
            {
                if (hud != null)
                    typeof(MinimalHudController).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(hud, null);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InventoryPanelUI_EquippedBadge_NoDuplicateMasksAndNoFlashlightLockpickBug()
        {
            var locale = CreateLocale();
            var root = new GameObject("InvEquipRoot", typeof(RectTransform));
            var maskA = ScriptableObject.CreateInstance<ItemSO>();
            maskA.Id = "mask_bandana";
            maskA.Category = ItemCategory.Gear;
            maskA.GearSlot = GearSlot.FaceMask;
            maskA.MaxStack = 1;

            var maskB = ScriptableObject.CreateInstance<ItemSO>();
            maskB.Id = "mask_ski";
            maskB.Category = ItemCategory.Gear;
            maskB.GearSlot = GearSlot.FaceMask;
            maskB.MaxStack = 1;

            var flashlight = ScriptableObject.CreateInstance<ItemSO>();
            flashlight.Id = "item_flashlight";
            flashlight.Category = ItemCategory.Gear;
            flashlight.GearSlot = GearSlot.Flashlight;
            flashlight.MaxStack = 1;

            var lockpick = ScriptableObject.CreateInstance<ItemSO>();
            lockpick.Id = "item_lockpick";
            lockpick.Category = ItemCategory.Tool;
            lockpick.MaxStack = 3;

            try
            {
                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(maskA, 1));      // slot 0
                Assert.IsTrue(bag.TryAdd(maskB, 1));      // slot 1
                Assert.IsTrue(bag.TryAdd(flashlight, 1)); // slot 2
                Assert.IsTrue(bag.TryAdd(lockpick, 1));   // slot 3

                var equip = new PlayerEquipmentState(bag);
                equip.EquipGearById("mask_ski");          // only slot 1 should get EQ
                equip.SelectHotbarSlot(3);                // lockpick active on slot 3; flashlight is NOT equipped

                var panel = root.AddComponent<InventoryPanelUI>();
                panel.Configure(bag, equip, null, null, locale);
                panel.Open(false);

                Assert.IsNull(panel.BagGridRoot.Find("BagSlot_0/StateTag"), "Unequipped mask must not show EQ");
                var maskBTag = panel.BagGridRoot.Find("BagSlot_1/StateTag/TagText")?.GetComponent<Text>();
                Assert.IsNotNull(maskBTag, "Equipped mask must show EQ");
                Assert.AreEqual("EQ", maskBTag.text);

                Assert.IsNull(panel.BagGridRoot.Find("BagSlot_2/StateTag"), "Flashlight must not show EQ when only lockpick is active");
                var lockpickTag = panel.BagGridRoot.Find("BagSlot_3/StateTag/TagText")?.GetComponent<Text>();
                Assert.IsNotNull(lockpickTag, "Active selected lockpick must show EQ");
                Assert.AreEqual("EQ", lockpickTag.text);

                panel.Close();
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(maskA);
                Object.DestroyImmediate(maskB);
                Object.DestroyImmediate(flashlight);
                Object.DestroyImmediate(lockpick);
            }
        }

        [Test]
        public void ProceduralUiSprites_ResolveItemCategoryKey_PrioritizesWeaponOverStolen()
        {
            var stolenWeapon = ScriptableObject.CreateInstance<WeaponSO>();
            stolenWeapon.Id = "navaja_robada";
            stolenWeapon.Category = ItemCategory.Weapon;
            stolenWeapon.IsStolenGoods = true;
            try
            {
                Assert.AreEqual("weapon", ProceduralUiSprites.ResolveItemCategoryKey(stolenWeapon));
            }
            finally
            {
                Object.DestroyImmediate(stolenWeapon);
            }
        }
    }
}
