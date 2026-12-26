using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Always-visible HUD Croto hotbar (6 square cards inside a sleek dark slate dock matching BurnerPhoneUI).
    /// Shows key badge 1..6, procedural category icon, short name, quantity, amber selection border + 1.06x scale,
    /// and crimson border for stolen goods.
    /// </summary>
    public class HotbarHudView : MonoBehaviour
    {
        public static readonly Color NormalSlotColor = new Color(0.17f, 0.21f, 0.29f, 0.96f);
        public static readonly Color SelectedSlotColor = new Color(0.95f, 0.72f, 0.16f, 0.98f);
        public static readonly Color StolenSlotColor = new Color(0.80f, 0.20f, 0.17f, 0.98f);

        private static readonly Color DockSlateColor = new Color(0.078f, 0.098f, 0.137f, 0.95f);
        private static readonly Color SlotInnerColor = new Color(0.051f, 0.067f, 0.094f, 0.96f);
        private static readonly Color SlotInnerSelectedColor = new Color(0.105f, 0.118f, 0.145f, 0.98f);
        private static readonly Color KeyBadgeBgNormal = new Color(0.12f, 0.15f, 0.21f, 0.95f);
        private static readonly Color KeyBadgeBgSelected = new Color(0.95f, 0.72f, 0.16f, 0.98f);

        [SerializeField] private int hotbarSlots = 6;
        [SerializeField] private Font uiFont;

        private readonly RectTransform[] _slotRects = new RectTransform[6];
        private readonly Image[] _slotBackgrounds = new Image[6];
        private readonly Image[] _slotInnerFills = new Image[6];
        private readonly Image[] _slotIcons = new Image[6];
        private readonly Image[] _slotKeyBadgeBgs = new Image[6];
        private readonly Text[] _slotKeyBadges = new Text[6];
        private readonly Text[] _slotLabels = new Text[6];
        private RectTransform _root;
        private Text _selectedNameText;
        private Text _badgeText;
        private GameObject _selectedNamePill;
        private GameObject _badgePill;
        private bool _built;
        private bool _subscribed;
        private InventoryBag _bag;
        private PlayerEquipmentState _equipment;
        private LocaleService _locale;
        private float _selectedNameFadeTimer;

        public bool IsBuilt => _built;
        public Text SelectedNameText => _selectedNameText;
        public Text BadgeText => _badgeText;

        public Text GetSlotLabel(int index)
        {
            return index >= 0 && index < _slotLabels.Length ? _slotLabels[index] : null;
        }

        public Image GetSlotBackground(int index)
        {
            return index >= 0 && index < _slotBackgrounds.Length ? _slotBackgrounds[index] : null;
        }

        public Image GetSlotIcon(int index)
        {
            return index >= 0 && index < _slotIcons.Length ? _slotIcons[index] : null;
        }

        public Text GetSlotKeyBadge(int index)
        {
            return index >= 0 && index < _slotKeyBadges.Length ? _slotKeyBadges[index] : null;
        }

        public RectTransform GetSlotRect(int index)
        {
            return index >= 0 && index < _slotRects.Length ? _slotRects[index] : null;
        }

        public void SetLocaleService(LocaleService locale)
        {
            _locale = locale;
            Refresh(_bag, _equipment);
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        public void Refresh(InventoryBag bag, PlayerEquipmentState equipment)
        {
            if (bag != null) _bag = bag;
            if (equipment != null) _equipment = equipment;
            EnsureBuilt();
            Subscribe();

            int slots = Mathf.Min(hotbarSlots, _slotLabels.Length);
            for (int i = 0; i < slots; i++)
            {
                var label = _slotLabels[i];
                var background = _slotBackgrounds[i];
                var innerFill = _slotInnerFills[i];
                var icon = _slotIcons[i];
                var keyBg = _slotKeyBadgeBgs[i];
                var keyTxt = _slotKeyBadges[i];
                var slotRt = _slotRects[i];
                if (label == null) continue;

                InventorySlot slot = _bag != null && i < _bag.Slots.Count ? _bag.Slots[i] : null;
                ItemSO item = slot != null && slot.Count > 0 ? slot.Item : null;
                int count = item != null ? slot.Count : 0;
                bool selected = _equipment != null && _equipment.SelectedSlotIndex == i;
                bool stolen = item != null && item.IsStolenGoods;

                label.text = item != null
                    ? $"{TruncateLabel(ShortName(item), 10)}\nx{count}"
                    : "-";
                label.color = item != null
                    ? (selected ? new Color(1f, 0.96f, 0.84f, 1f) : new Color(0.90f, 0.94f, 0.99f, 0.96f))
                    : new Color(0.42f, 0.48f, 0.58f, 0.65f);

                if (icon != null)
                {
                    if (item != null)
                    {
                        string catKey = ProceduralUiSprites.ResolveItemCategoryKey(item);
                        icon.sprite = item.Icon != null ? item.Icon : ProceduralUiSprites.GetItemCategoryIcon(catKey);
                        icon.color = item.Icon != null ? Color.white : ProceduralUiSprites.GetItemCategoryColor(catKey);
                        icon.enabled = true;
                    }
                    else
                    {
                        icon.sprite = null;
                        icon.enabled = false;
                    }
                }

                if (background != null)
                {
                    background.color = selected
                        ? SelectedSlotColor
                        : (stolen ? StolenSlotColor : NormalSlotColor);
                }
                if (innerFill != null)
                {
                    innerFill.color = selected ? SlotInnerSelectedColor : SlotInnerColor;
                }
                if (keyBg != null)
                {
                    keyBg.color = selected ? KeyBadgeBgSelected : KeyBadgeBgNormal;
                }
                if (keyTxt != null)
                {
                    keyTxt.color = selected ? new Color(0.08f, 0.09f, 0.12f, 1f) : new Color(0.76f, 0.83f, 0.92f, 0.92f);
                }
                if (slotRt != null)
                {
                    slotRt.localScale = selected ? Vector3.one * 1.06f : Vector3.one;
                    if (selected) slotRt.SetAsLastSibling();
                }
            }

            RefreshSelectedName();
            RefreshBadges();
        }

        private void Update()
        {
            if (_selectedNameText == null || _selectedNameFadeTimer <= 0f) return;
            _selectedNameFadeTimer -= Time.deltaTime;
            if (_selectedNameFadeTimer <= 0.5f)
            {
                float alpha = Mathf.Clamp01(_selectedNameFadeTimer / 0.5f);
                var c = _selectedNameText.color;
                c.a = alpha;
                _selectedNameText.color = c;
                if (_selectedNamePill != null)
                {
                    var img = _selectedNamePill.GetComponent<Image>();
                    if (img != null)
                    {
                        var ic = img.color;
                        ic.a = alpha * 0.86f;
                        img.color = ic;
                    }
                }
            }
        }

        private void RefreshSelectedName()
        {
            if (_selectedNameText == null) return;
            ItemSO item = null;
            int count = 0;
            if (_bag != null && _equipment != null)
            {
                int idx = _equipment.SelectedSlotIndex;
                if (idx >= 0 && idx < _bag.Slots.Count)
                {
                    var slot = _bag.Slots[idx];
                    if (slot != null && slot.Count > 0) { item = slot.Item; count = slot.Count; }
                }
            }
            _selectedNameText.text = item != null
                ? $"{ShortName(item)} x{count}"
                : Loc("inventory_empty");
            var c = _selectedNameText.color;
            c.a = 1f;
            _selectedNameText.color = c;
            if (_selectedNamePill != null)
            {
                _selectedNamePill.SetActive(true);
                var img = _selectedNamePill.GetComponent<Image>();
                if (img != null)
                {
                    var ic = img.color;
                    ic.a = 0.86f;
                    img.color = ic;
                }
            }
            _selectedNameFadeTimer = 2.5f;
        }

        private void RefreshBadges()
        {
            if (_badgeText == null) return;
            string badges = string.Empty;
            if (_equipment != null)
            {
                if (_equipment.HasWeaponEquipped)
                {
                    var weapon = _equipment.GetEquippedWeapon();
                    badges = Loc("hud_weapon_active") + " " + (weapon != null ? ShortName(weapon) : string.Empty);
                }
                if (_equipment.IsMasked)
                {
                    if (!string.IsNullOrEmpty(badges)) badges += " · ";
                    badges += Loc("hud_mask_on");
                }
            }
            _badgeText.text = badges;
            if (_badgePill != null) _badgePill.SetActive(!string.IsNullOrEmpty(badges));
        }

        private string Loc(string key)
        {
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            if (locale == null) return key;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? key : value;
        }

        private static string TruncateLabel(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s ?? string.Empty;
            return s.Substring(0, maxLen - 1) + "…";
        }

        private static string ShortName(ItemSO item)
        {
            if (item == null) return string.Empty;
            try
            {
                if (item.DisplayName != null && !item.DisplayName.IsEmpty)
                {
                    string localized = item.DisplayName.GetLocalizedString();
                    if (!string.IsNullOrEmpty(localized)) return localized;
                }
            }
            catch
            {
                // Localization tables may be unavailable in tests; fall back to the stable item id.
            }
            return item.Id;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            int slots = Mathf.Min(hotbarSlots, _slotLabels.Length);
            float slotSize = 74f;
            float gap = 8f;
            float totalSlotsWidth = slots * slotSize + (slots - 1) * gap;
            float dockWidth = totalSlotsWidth + 24f;
            float dockHeight = slotSize + 20f;

            var rootGo = new GameObject("HotbarRoot", typeof(RectTransform));
            rootGo.layer = gameObject.layer;
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.GetComponent<RectTransform>();
            _root.anchorMin = new Vector2(0.5f, 0f);
            _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0f);
            _root.anchoredPosition = new Vector2(0f, 12f);
            _root.sizeDelta = new Vector2(dockWidth, dockHeight + 48f);

            // Dock chassis styled like BurnerPhoneUI
            var dockGo = new GameObject("HotbarDock", typeof(RectTransform));
            dockGo.layer = rootGo.layer;
            dockGo.transform.SetParent(rootGo.transform, false);
            var dockRt = dockGo.GetComponent<RectTransform>();
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = Vector2.zero;
            dockRt.sizeDelta = new Vector2(dockWidth, dockHeight);
            var dockImg = dockGo.AddComponent<Image>();
            dockImg.sprite = ProceduralUiSprites.GetRoundedRect(18);
            dockImg.type = Image.Type.Sliced;
            dockImg.color = DockSlateColor;
            dockImg.raycastTarget = false;
            var dockShadow = dockGo.AddComponent<Shadow>();
            dockShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            dockShadow.effectDistance = new Vector2(0f, -5f);

            // Subtle amber top accent line on dock
            var accentGo = new GameObject("DockTopAccent", typeof(RectTransform));
            accentGo.layer = dockGo.layer;
            accentGo.transform.SetParent(dockGo.transform, false);
            var accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0.5f, 1f);
            accentRt.anchorMax = new Vector2(0.5f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.anchoredPosition = new Vector2(0f, -2f);
            accentRt.sizeDelta = new Vector2(dockWidth - 52f, 2f);
            var accentImg = accentGo.AddComponent<Image>();
            accentImg.color = new Color(0.95f, 0.72f, 0.16f, 0.75f);
            accentImg.raycastTarget = false;

            float startX = -totalSlotsWidth * 0.5f + slotSize * 0.5f;
            for (int i = 0; i < slots; i++)
            {
                var slotGo = new GameObject($"HotbarSlot_{i + 1}", typeof(RectTransform));
                slotGo.layer = dockGo.layer;
                slotGo.transform.SetParent(dockGo.transform, false);
                var rt = slotGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(startX + i * (slotSize + gap), 0f);
                rt.sizeDelta = new Vector2(slotSize, slotSize);
                _slotRects[i] = rt;

                // Outer frame (border tinted by state: normal/selected/stolen)
                var frameImg = slotGo.AddComponent<Image>();
                frameImg.sprite = ProceduralUiSprites.GetSlotFrameSprite();
                frameImg.type = Image.Type.Sliced;
                frameImg.color = NormalSlotColor;
                frameImg.raycastTarget = false;
                var slotShadow = slotGo.AddComponent<Shadow>();
                slotShadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                slotShadow.effectDistance = new Vector2(0f, -2f);
                _slotBackgrounds[i] = frameImg;

                // Inner dark recessed plate
                var innerGo = new GameObject("InnerFill", typeof(RectTransform));
                innerGo.layer = slotGo.layer;
                innerGo.transform.SetParent(slotGo.transform, false);
                var irt = innerGo.GetComponent<RectTransform>();
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = new Vector2(2.5f, 2.5f);
                irt.offsetMax = new Vector2(-2.5f, -2.5f);
                var innerImg = innerGo.AddComponent<Image>();
                innerImg.sprite = ProceduralUiSprites.GetRoundedRect(10);
                innerImg.type = Image.Type.Sliced;
                innerImg.color = SlotInnerColor;
                innerImg.raycastTarget = false;
                _slotInnerFills[i] = innerImg;

                // Category icon centered slightly above bottom caption
                var iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.layer = slotGo.layer;
                iconGo.transform.SetParent(slotGo.transform, false);
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = new Vector2(0f, 10f);
                iconRt.sizeDelta = new Vector2(28f, 28f);
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconImg.enabled = false;
                _slotIcons[i] = iconImg;

                // Key badge (1..6) top-left
                var keyGo = new GameObject("KeyBadge", typeof(RectTransform));
                keyGo.layer = slotGo.layer;
                keyGo.transform.SetParent(slotGo.transform, false);
                var keyRt = keyGo.GetComponent<RectTransform>();
                keyRt.anchorMin = new Vector2(0f, 1f);
                keyRt.anchorMax = new Vector2(0f, 1f);
                keyRt.pivot = new Vector2(0f, 1f);
                keyRt.anchoredPosition = new Vector2(4f, -4f);
                keyRt.sizeDelta = new Vector2(17f, 17f);
                var keyImg = keyGo.AddComponent<Image>();
                keyImg.sprite = ProceduralUiSprites.GetRoundedRect(5);
                keyImg.type = Image.Type.Sliced;
                keyImg.color = KeyBadgeBgNormal;
                keyImg.raycastTarget = false;
                _slotKeyBadgeBgs[i] = keyImg;

                var keyTxtGo = new GameObject("KeyText", typeof(RectTransform));
                keyTxtGo.layer = keyGo.layer;
                keyTxtGo.transform.SetParent(keyGo.transform, false);
                var ktrt = keyTxtGo.GetComponent<RectTransform>();
                ktrt.anchorMin = Vector2.zero;
                ktrt.anchorMax = Vector2.one;
                ktrt.offsetMin = Vector2.zero;
                ktrt.offsetMax = Vector2.zero;
                var keyTxt = keyTxtGo.AddComponent<Text>();
                keyTxt.font = font;
                keyTxt.fontSize = 10;
                keyTxt.fontStyle = FontStyle.Bold;
                keyTxt.alignment = TextAnchor.MiddleCenter;
                keyTxt.color = new Color(0.76f, 0.83f, 0.92f, 0.92f);
                keyTxt.raycastTarget = false;
                keyTxt.text = (i + 1).ToString();
                _slotKeyBadges[i] = keyTxt;

                // Footer strip for short name + xN count (keeps full compatibility with GetSlotLabel)
                var labelBgGo = new GameObject("CaptionBg", typeof(RectTransform));
                labelBgGo.layer = slotGo.layer;
                labelBgGo.transform.SetParent(slotGo.transform, false);
                var lbrt = labelBgGo.GetComponent<RectTransform>();
                lbrt.anchorMin = new Vector2(0f, 0f);
                lbrt.anchorMax = new Vector2(1f, 0f);
                lbrt.pivot = new Vector2(0.5f, 0f);
                lbrt.anchoredPosition = new Vector2(0f, 3f);
                lbrt.sizeDelta = new Vector2(-8f, 28f);
                var labelBgImg = labelBgGo.AddComponent<Image>();
                labelBgImg.sprite = ProceduralUiSprites.GetRoundedRect(6);
                labelBgImg.type = Image.Type.Sliced;
                labelBgImg.color = new Color(0.08f, 0.11f, 0.16f, 0.78f);
                labelBgImg.raycastTarget = false;

                var labelGo = new GameObject("Label", typeof(RectTransform));
                labelGo.layer = slotGo.layer;
                labelGo.transform.SetParent(labelBgGo.transform, false);
                var lrt = labelGo.GetComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(2f, 1f);
                lrt.offsetMax = new Vector2(-2f, -1f);
                var text = labelGo.AddComponent<Text>();
                text.font = font;
                text.fontSize = 10;
                text.lineSpacing = 0.90f;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = Color.white;
                text.raycastTarget = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.text = "-";
                _slotLabels[i] = text;
            }

            _selectedNamePill = CreatePill(rootGo.transform, "SelectedNamePill", new Vector2(0f, dockHeight + 6f), new Vector2(210f, 20f), new Color(0.078f, 0.098f, 0.137f, 0.86f));
            _selectedNameText = CreatePillText(_selectedNamePill.transform, "SelectedNameText", string.Empty, font, 11, new Color(1f, 0.92f, 0.74f));

            _badgePill = CreatePill(rootGo.transform, "BadgePill", new Vector2(0f, dockHeight + 29f), new Vector2(260f, 18f), new Color(0.14f, 0.11f, 0.06f, 0.90f));
            _badgeText = CreatePillText(_badgePill.transform, "BadgeText", string.Empty, font, 10, SelectedSlotColor);
            _badgePill.SetActive(false);
        }

        private static GameObject CreatePill(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetRoundedRect(10);
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = false;
            return go;
        }

        private static Text CreatePillText(Transform parent, string name, string content, Font font, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 0f);
            rt.offsetMax = new Vector2(-8f, 0f);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Subscribe<HotbarSelectionChangedEvent>(HandleHotbarSelectionChanged);
            EventBus.Subscribe<EquipmentChangedEvent>(HandleEquipmentChanged);
            if (CoreServices.LocaleService != null) CoreServices.LocaleService.OnLocaleChanged += HandleLocaleChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Unsubscribe<HotbarSelectionChangedEvent>(HandleHotbarSelectionChanged);
            EventBus.Unsubscribe<EquipmentChangedEvent>(HandleEquipmentChanged);
            if (CoreServices.LocaleService != null) CoreServices.LocaleService.OnLocaleChanged -= HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _) => Refresh(_bag, _equipment);

        private void HandleInventoryChanged(InventoryChangedEvent evt) => Refresh(_bag, _equipment);
        private void HandleHotbarSelectionChanged(HotbarSelectionChangedEvent evt) => Refresh(_bag, _equipment);
        private void HandleEquipmentChanged(EquipmentChangedEvent evt) => Refresh(_bag, _equipment);
    }
}
