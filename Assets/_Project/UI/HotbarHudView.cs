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
    /// Always-visible HUD Croto hotbar (6 compact slots) with quantities, active selection
    /// highlight and weapon/mask badges. Rebuilds itself if no scene references are wired.
    /// </summary>
    public class HotbarHudView : MonoBehaviour
    {
        public static readonly Color NormalSlotColor = new Color(0.22f, 0.18f, 0.13f, 0.82f);
        public static readonly Color SelectedSlotColor = new Color(0.95f, 0.72f, 0.16f, 0.95f);
        public static readonly Color StolenSlotColor = new Color(0.65f, 0.16f, 0.13f, 0.9f);

        [SerializeField] private int hotbarSlots = 6;
        [SerializeField] private Font uiFont;

        private readonly Text[] _slotLabels = new Text[6];
        private readonly Image[] _slotBackgrounds = new Image[6];
        private RectTransform _root;
        private Text _selectedNameText;
        private Text _badgeText;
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
                if (label == null) continue;

                InventorySlot slot = _bag != null && i < _bag.Slots.Count ? _bag.Slots[i] : null;
                ItemSO item = slot != null && slot.Count > 0 ? slot.Item : null;
                int count = item != null ? slot.Count : 0;
                label.text = item != null
                    ? $"{i + 1} {ShortName(item)} x{count}"
                    : $"{i + 1} -";

                if (background != null)
                {
                    bool selected = _equipment != null && _equipment.SelectedSlotIndex == i;
                    background.color = selected
                        ? SelectedSlotColor
                        : (item != null && item.IsStolenGoods ? StolenSlotColor : NormalSlotColor);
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
                var c = _selectedNameText.color;
                c.a = Mathf.Clamp01(_selectedNameFadeTimer / 0.5f);
                _selectedNameText.color = c;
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
        }

        private string Loc(string key)
        {
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            if (locale == null) return key;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? key : value;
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

            var rootGo = new GameObject("HotbarRoot", typeof(RectTransform));
            rootGo.layer = gameObject.layer;
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.GetComponent<RectTransform>();
            _root.anchorMin = new Vector2(0.5f, 0f);
            _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0f);
            _root.anchoredPosition = new Vector2(0f, 12f);
            _root.sizeDelta = new Vector2(560f, 96f);

            int slots = Mathf.Min(hotbarSlots, _slotLabels.Length);
            float slotWidth = 82f;
            float gap = 6f;
            float totalWidth = slots * slotWidth + (slots - 1) * gap;
            float startX = -totalWidth * 0.5f + slotWidth * 0.5f;

            for (int i = 0; i < slots; i++)
            {
                var slotGo = new GameObject($"HotbarSlot_{i + 1}", typeof(RectTransform));
                slotGo.layer = rootGo.layer;
                slotGo.transform.SetParent(rootGo.transform, false);
                var rt = slotGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(startX + i * (slotWidth + gap), 0f);
                rt.sizeDelta = new Vector2(slotWidth, 62f);

                var image = slotGo.AddComponent<Image>();
                image.sprite = ProceduralUiSprites.GetWetCardboardSprite();
                image.type = Image.Type.Sliced;
                image.color = NormalSlotColor;
                var slotShadow = slotGo.AddComponent<Shadow>();
                slotShadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                slotShadow.effectDistance = new Vector2(0f, -3f);
                _slotBackgrounds[i] = image;

                var labelGo = new GameObject("Label", typeof(RectTransform));
                labelGo.layer = slotGo.layer;
                labelGo.transform.SetParent(slotGo.transform, false);
                var lrt = labelGo.GetComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(4f, 4f);
                lrt.offsetMax = new Vector2(-4f, -4f);
                var text = labelGo.AddComponent<Text>();
                text.font = font;
                text.fontSize = 11;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = Color.white;
                text.raycastTarget = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.text = $"{i + 1} -";
                _slotLabels[i] = text;
            }

            _selectedNameText = CreateText(rootGo.transform, "SelectedNameText", string.Empty, new Vector2(0f, 66f), font, 13, new Color(1f, 0.92f, 0.74f));
            _badgeText = CreateText(rootGo.transform, "BadgeText", string.Empty, new Vector2(0f, 84f), font, 11, new Color(0.95f, 0.72f, 0.16f));
        }

        private static Text CreateText(Transform parent, string name, string content, Vector2 anchoredPos, Font font, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(360f, 18f);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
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
