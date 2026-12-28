using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Inventory and tent-stash overlay styled like BurnerPhoneUI (#141923 slate, #F2B829 amber accents,
    /// subtle duct-tape and corner crack). Uses 4-column grids of 78×78 square item slots plus a bottom
    /// detail & action bar for clear use/equip, drop, store and take actions.
    /// </summary>
    public class InventoryPanelUI : MonoBehaviour
    {
        private static readonly Color ChassisSlateColor = new Color(0.078f, 0.098f, 0.137f, 0.98f);
        private static readonly Color RimSlateColor = new Color(0.20f, 0.24f, 0.32f, 0.70f);
        private static readonly Color RecessedPanelColor = new Color(0.051f, 0.067f, 0.094f, 0.95f);
        private static readonly Color AmberAccentColor = new Color(0.95f, 0.72f, 0.16f, 1f);
        private static readonly Color SlotNormalFrameColor = new Color(0.18f, 0.22f, 0.30f, 0.96f);
        private static readonly Color SlotEmptyFrameColor = new Color(0.12f, 0.15f, 0.20f, 0.58f);
        private static readonly Color SlotEquippedFrameColor = new Color(0.86f, 0.66f, 0.22f, 0.98f);
        private static readonly Color SlotStolenFrameColor = new Color(0.82f, 0.22f, 0.18f, 0.98f);

        private const int GridColumns = 4;
        private const float SlotSizePx = 78f;
        private const float SlotSpacingPx = 8f;
        private const float GridWidthPx = GridColumns * SlotSizePx + (GridColumns - 1) * SlotSpacingPx + 20f;

        [SerializeField] private Font uiFont;
        [SerializeField] private InputActionAsset inputActions;

        private RectTransform _panelRoot;
        private GameObject _backdropRoot;
        private Button _closeButton;
        private Text _bagTitleText;
        private RectTransform _bagScrollRt;
        private ScrollRect _bagScrollRect;
        private GameObject _bagMoreHint;
        private RectTransform _bagContainer;
        private RectTransform _bagTitleRt;
        private RectTransform _stashScrollRt;
        private ScrollRect _stashScrollRect;
        private GameObject _stashMoreHint;
        private RectTransform _stashContainer;
        private GameObject _stashColumn;
        private RectTransform _cashContainer;
        private Text _titleText;
        private Text _equipmentText;
        private Text _stashTitleText;

        private Image _detailIconImage;
        private Text _detailNameText;
        private Text _detailMetaText;
        private RectTransform _detailActionsRoot;

        private bool _built;
        private bool _isOpen;
        private bool _isTentMode;
        private int _selectedBagSlotIndex = -1;
        private int _selectedStashSlotIndex = -1;
        private InventoryBag _bag;
        private PlayerEquipmentState _equipment;
        private TentStash _stash;
        private WalletSystem _wallet;
        private SurvivalRuntime _survival;
        private LocaleService _locale;
        private LocaleService _boundLocale;
        private InputAction _toggleAction;
        private InputAction _closeAction;
        private InputAction _pauseAction;
        private FirstPersonController _fps;
        private bool _subscribed;
        private bool _savedMovementLocked;
        private bool _savedPauseSuppressed;

        public bool IsOpen => _isOpen;
        public bool IsTentMode => _isTentMode;
        public Text TitleText => _titleText;
        public Text EquipmentText => _equipmentText;
        public int SelectedBagSlotIndex => _selectedBagSlotIndex;
        public int SelectedStashSlotIndex => _selectedStashSlotIndex;
        public int BagSlotCount => _bagContainer != null ? _bagContainer.childCount : 0;
        public int StashSlotCount => _stashContainer != null ? _stashContainer.childCount : 0;
        public RectTransform BagGridRoot => _bagContainer;
        public RectTransform StashGridRoot => _stashContainer;
        public Text DetailNameText => _detailNameText;
        public Text DetailMetaText => _detailMetaText;

        public void Configure(
            InventoryBag bag,
            PlayerEquipmentState equipment,
            TentStash stash = null,
            WalletSystem wallet = null,
            LocaleService locale = null,
            SurvivalRuntime survival = null)
        {
            _bag = bag;
            _equipment = equipment;
            _stash = stash;
            _wallet = wallet;
            if (locale != null) _locale = locale;
            if (survival != null) _survival = survival;
            BindLocale();
        }

        public void SetLocaleService(LocaleService locale)
        {
            _locale = locale;
            BindLocale();
            if (_isOpen) RefreshUi();
        }

        private void BindLocale()
        {
            var target = _locale != null ? _locale : CoreServices.LocaleService;
            if (object.ReferenceEquals(_boundLocale, target)) return;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
            _boundLocale = target;
            if (_boundLocale != null) _boundLocale.OnLocaleChanged += HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            if (_isOpen) RefreshUi();
        }

        public void BindInput(InputActionAsset actions)
        {
            inputActions = actions;
            if (actions == null)
            {
                _toggleAction = null;
                _closeAction = null;
                _pauseAction = null;
                return;
            }
            var onFoot = actions.FindActionMap("OnFoot", false);
            _toggleAction = onFoot != null ? onFoot.FindAction("ToggleInventory", false) : null;
            _pauseAction = onFoot != null ? onFoot.FindAction("Pause", false) : null;
            var overlay = actions.FindActionMap("OverlayUI", false);
            _closeAction = overlay != null ? overlay.FindAction("Close", false) : null;
        }

        public void SelectBagSlot(int bagSlotIndex)
        {
            _selectedStashSlotIndex = -1;
            _selectedBagSlotIndex = (_bag != null && bagSlotIndex >= 0 && bagSlotIndex < _bag.Slots.Count)
                ? bagSlotIndex
                : -1;
            if (_isOpen) RefreshUi();
        }

        public void SelectStashSlot(int stashSlotIndex)
        {
            _selectedBagSlotIndex = -1;
            _selectedStashSlotIndex = (_stash != null && stashSlotIndex >= 0 && stashSlotIndex < _stash.Items.Slots.Count)
                ? stashSlotIndex
                : -1;
            if (_isOpen) RefreshUi();
        }

        private void Update()
        {
            if (_toggleAction != null && _toggleAction.WasPressedThisFrame())
            {
                if (_isOpen)
                {
                    Close();
                }
                else
                {
                    if (Application.isPlaying && _fps == null) _fps = FindAnyObjectByType<FirstPersonController>();
                    if (_fps != null && _fps.IsMovementLocked) return;
                    if (IsParkingGuideBusy()) return;
                    Open(IsNearPitchedTent());
                }
            }
            if (_isOpen && ((_closeAction != null && _closeAction.WasPressedThisFrame()) ||
                            (_pauseAction != null && _pauseAction.WasPressedThisFrame()) ||
                            (_isTentMode && Application.isPlaying && !IsNearPitchedTent(6f))))
            {
                _fps?.SuppressPauseForCurrentFrame();
                Close();
            }
        }

        public bool IsNearPitchedTent(float maxDistance = 3.5f)
        {
            if (_stash == null) return false;
            Transform anchor = _fps != null ? _fps.transform : (_survival != null ? _survival.transform : null);
            if (anchor == null) return false;
            var spots = FindObjectsByType<SleepSpotInteractable>();
            for (int i = 0; i < spots.Length; i++)
            {
                var spot = spots[i];
                if (spot == null || spot.IsCardboardFallback || spot.CurrentTentState != TentState.Pitched) continue;
                if (Vector3.Distance(anchor.position, spot.transform.position) <= maxDistance)
                {
                    return true;
                }
            }
            return false;
        }

        public void Open(bool includeTentStash)
        {
            if (IsParkingGuideBusy()) return;
            if (inputActions == null) BindInput(null);
            EnsureBuilt();
            BindLocale();
            if (!_subscribed)
            {
                _subscribed = true;
                EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
            }
            _isOpen = true;
            _isTentMode = includeTentStash;
            if (!_isTentMode) _selectedStashSlotIndex = -1;
            EnsureValidSelection();

            if (Application.isPlaying && _fps == null) _fps = FindAnyObjectByType<FirstPersonController>();
            if (_fps != null)
            {
                _savedMovementLocked = _fps.IsMovementLocked;
                _savedPauseSuppressed = _fps.IsPauseSuppressed;
                _fps.SetMovementLocked(true);
                _fps.SetPauseSuppressed(true);
            }
            if (_backdropRoot != null) _backdropRoot.SetActive(true);
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(true);
            RefreshUi();
        }

        private static bool IsParkingGuideBusy()
        {
            if (!Application.isPlaying) return false;
            var guide = UnityEngine.Object.FindAnyObjectByType<ParkingGuideController>();
            return guide != null && guide.IsBusy;
        }

        private void OnDisable()
        {
            if (_isOpen) Close();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_backdropRoot != null) _backdropRoot.SetActive(false);
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            if (_fps != null)
            {
                _fps.SetPauseSuppressed(_savedPauseSuppressed);
                _fps.SetMovementLocked(_savedMovementLocked);
            }
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            if (!_isOpen) return;
            EnsureValidSelection();
            RefreshUi();
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                _subscribed = false;
                EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
            }
            if (_boundLocale != null)
            {
                _boundLocale.OnLocaleChanged -= HandleLocaleChanged;
                _boundLocale = null;
            }
        }

        public bool MoveToTent(int bagSlotIndex)
        {
            if (_bag == null || _stash == null) return false;
            if (bagSlotIndex < 0 || bagSlotIndex >= _bag.Slots.Count) return false;
            var slot = _bag.Slots[bagSlotIndex];
            if (slot == null || slot.Item == null || slot.Count <= 0) return false;
            var item = slot.Item;
            int count = slot.Count;
            if (!_stash.Items.CanAdd(item, count)) return false;

            int removed = _bag.RemoveAtSlot(bagSlotIndex, count);
            if (removed <= 0) return false;
            if (!_stash.Items.TryAdd(item, removed))
            {
                _bag.TryAdd(item, removed);
                return false;
            }
            _equipment?.ReconcileWithInventory(_bag);
            EnsureValidSelection();
            if (_isOpen) RefreshUi();
            return true;
        }

        public bool MoveFromTent(int stashSlotIndex)
        {
            if (_bag == null || _stash == null) return false;
            if (stashSlotIndex < 0 || stashSlotIndex >= _stash.Items.Slots.Count) return false;
            var slot = _stash.Items.Slots[stashSlotIndex];
            if (slot == null || slot.Item == null || slot.Count <= 0) return false;
            var item = slot.Item;
            int count = slot.Count;
            if (!_bag.CanAdd(item, count)) return false;

            int removed = _stash.Items.RemoveAtSlot(stashSlotIndex, count);
            if (removed <= 0) return false;
            if (!_bag.TryAdd(item, removed))
            {
                _stash.Items.TryAdd(item, removed);
                return false;
            }
            _equipment?.ReconcileWithInventory(_bag);
            EnsureValidSelection();
            if (_isOpen) RefreshUi();
            return true;
        }

        public bool DropSlot(int bagSlotIndex)
        {
            if (_bag == null || bagSlotIndex < 0 || bagSlotIndex >= _bag.Slots.Count) return false;
            var slot = _bag.Slots[bagSlotIndex];
            if (slot == null || slot.Item == null || slot.Count <= 0) return false;
            int removed = _bag.RemoveAtSlot(bagSlotIndex, slot.Count);
            if (removed <= 0) return false;
            _equipment?.ReconcileWithInventory(_bag);
            EnsureValidSelection();
            if (_isOpen) RefreshUi();
            return true;
        }

        public bool UseSlot(int bagSlotIndex)
        {
            if (_bag == null || bagSlotIndex < 0 || bagSlotIndex >= _bag.Slots.Count) return false;
            var slot = _bag.Slots[bagSlotIndex];
            if (slot == null || slot.Item == null || slot.Count <= 0) return false;
            var item = slot.Item;

            if (item is ConsumableItemSO)
            {
                if (_survival == null) return false;
                bool consumed = _survival.UseHotbarSlot(bagSlotIndex);
                EnsureValidSelection();
                if (_isOpen) RefreshUi();
                return consumed;
            }
            if (item.GearSlot != GearSlot.None)
            {
                _equipment?.SelectHotbarSlot(bagSlotIndex);
                bool toggled = _equipment != null && _equipment.ToggleGear(item.GearSlot);
                if (_isOpen) RefreshUi();
                return toggled;
            }
            if (_equipment != null)
            {
                _equipment.SelectHotbarSlot(bagSlotIndex);
                if (_isOpen) RefreshUi();
                return true;
            }
            return false;
        }

        public bool DepositCash(int amount)
        {
            if (_stash == null || _wallet == null || amount <= 0) return false;
            bool ok = _stash.DepositCash(_wallet, amount);
            if (_isOpen) RefreshUi();
            return ok;
        }

        public bool WithdrawCash(int amount)
        {
            if (_stash == null || _wallet == null || amount <= 0) return false;
            bool ok = _stash.WithdrawCash(_wallet, amount);
            if (_isOpen) RefreshUi();
            return ok;
        }

        private void EnsureValidSelection()
        {
            if (_selectedStashSlotIndex >= 0)
            {
                if (!_isTentMode || _stash == null || _selectedStashSlotIndex >= _stash.Items.Slots.Count ||
                    IsSlotEmpty(_stash.Items.Slots[_selectedStashSlotIndex]))
                {
                    _selectedStashSlotIndex = -1;
                }
            }
            if (_selectedBagSlotIndex >= 0)
            {
                if (_bag == null || _selectedBagSlotIndex >= _bag.Slots.Count || IsSlotEmpty(_bag.Slots[_selectedBagSlotIndex]))
                {
                    _selectedBagSlotIndex = -1;
                }
            }
            if (_selectedBagSlotIndex < 0 && _selectedStashSlotIndex < 0 && _bag != null)
            {
                for (int i = 0; i < _bag.Slots.Count; i++)
                {
                    if (!IsSlotEmpty(_bag.Slots[i]))
                    {
                        _selectedBagSlotIndex = i;
                        break;
                    }
                }
            }
        }

        private static bool IsSlotEmpty(InventorySlot slot)
        {
            return slot == null || slot.Item == null || slot.Count <= 0;
        }

        private bool IsBagSlotEquipped(int slotIndex, ItemSO item)
        {
            if (_equipment == null || item == null) return false;
            if (item.Category == ItemCategory.Weapon)
                return _equipment.HasWeaponEquipped && _equipment.ActiveWeaponHotbarIndex == slotIndex;
            if (item.Category == ItemCategory.Tool && item.Id == "item_lockpick")
                return _equipment.IsLockpickActive && _equipment.SelectedSlotIndex == slotIndex;
            if (item.GearSlot != GearSlot.None)
                return _equipment.GetEquippedGearId(item.GearSlot) == item.Id;
            return false;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _backdropRoot = CreateModalBackdrop();
            var panelGo = new GameObject("InventoryPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            panelGo.transform.SetAsLastSibling();
            _panelRoot = panelGo.GetComponent<RectTransform>();
            _panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRoot.pivot = new Vector2(0.5f, 0.5f);
            _panelRoot.anchoredPosition = Vector2.zero;
            _panelRoot.sizeDelta = new Vector2(820f, 572f);

            var bg = panelGo.AddComponent<Image>();
            bg.sprite = ProceduralUiSprites.GetRoundedRect(22);
            bg.type = Image.Type.Sliced;
            bg.color = ChassisSlateColor;
            var shadow = panelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -10f);

            // Subtle inner metallic rim like BurnerPhoneUI
            var rimGo = new GameObject("InnerRim", typeof(RectTransform));
            rimGo.layer = panelGo.layer;
            rimGo.transform.SetParent(panelGo.transform, false);
            var rimRt = rimGo.GetComponent<RectTransform>();
            rimRt.anchorMin = Vector2.zero;
            rimRt.anchorMax = Vector2.one;
            rimRt.offsetMin = new Vector2(3f, 3f);
            rimRt.offsetMax = new Vector2(-3f, -3f);
            var rimImg = rimGo.AddComponent<Image>();
            rimImg.sprite = ProceduralUiSprites.GetRoundedRect(20);
            rimImg.type = Image.Type.Sliced;
            rimImg.color = RimSlateColor;
            rimImg.raycastTarget = false;

            var innerSurface = new GameObject("Surface", typeof(RectTransform));
            innerSurface.layer = panelGo.layer;
            innerSurface.transform.SetParent(panelGo.transform, false);
            var surfRt = innerSurface.GetComponent<RectTransform>();
            surfRt.anchorMin = Vector2.zero;
            surfRt.anchorMax = Vector2.one;
            surfRt.offsetMin = new Vector2(5f, 5f);
            surfRt.offsetMax = new Vector2(-5f, -5f);
            var surfImg = innerSurface.AddComponent<Image>();
            surfImg.sprite = ProceduralUiSprites.GetRoundedRect(18);
            surfImg.type = Image.Type.Sliced;
            surfImg.color = ChassisSlateColor;
            surfImg.raycastTarget = false;

            // Amber top accent bar
            var topBar = new GameObject("TopAccent", typeof(RectTransform));
            topBar.layer = panelGo.layer;
            topBar.transform.SetParent(panelGo.transform, false);
            var topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -4f);
            topRt.sizeDelta = new Vector2(-48f, 4f);
            var topImg = topBar.AddComponent<Image>();
            topImg.color = AmberAccentColor;
            topImg.raycastTarget = false;

            // Subtle corner screen crack matching BurnerPhoneUI
            var crackGo = new GameObject("CornerCrackOverlay", typeof(RectTransform));
            crackGo.layer = panelGo.layer;
            crackGo.transform.SetParent(panelGo.transform, false);
            var crackRt = crackGo.GetComponent<RectTransform>();
            crackRt.anchorMin = new Vector2(1f, 1f);
            crackRt.anchorMax = new Vector2(1f, 1f);
            crackRt.pivot = new Vector2(1f, 1f);
            crackRt.anchoredPosition = new Vector2(-6f, -6f);
            crackRt.sizeDelta = new Vector2(128f, 128f);
            var crackImg = crackGo.AddComponent<Image>();
            crackImg.sprite = ProceduralUiSprites.GetScreenCrackOverlay();
            crackImg.color = new Color(0.88f, 0.94f, 1f, 0.16f);
            crackImg.raycastTarget = false;

            // Discrete duct-tape strips pinning top corners
            CreateTapeStrip(panelGo.transform, "TapeTL", new Vector2(0f, 1f), new Vector2(20f, -8f), 26f, new Color(0.32f, 0.36f, 0.43f, 0.82f));
            CreateTapeStrip(panelGo.transform, "TapeTR", new Vector2(1f, 1f), new Vector2(-20f, -8f), -26f, new Color(0.14f, 0.15f, 0.19f, 0.90f));

            // Header bar
            _titleText = CreateText(panelGo.transform, "Title", string.Empty, new Vector2(-56f, 252f), new Vector2(620f, 34f), 21, font, AmberAccentColor, FontStyle.Bold, TextAnchor.MiddleLeft);
            _closeButton = CreateActionButton(panelGo.transform, "CloseBtn", Loc("inventory_close", "Cerrar [Esc]"), new Vector2(332f, 252f), new Vector2(114f, 30f), Close, new Color(0.46f, 0.16f, 0.18f, 0.96f), 12);

            // Equipment status pill
            var eqCard = new GameObject("EquipmentCard", typeof(RectTransform));
            eqCard.layer = panelGo.layer;
            eqCard.transform.SetParent(panelGo.transform, false);
            var eqRt = eqCard.GetComponent<RectTransform>();
            eqRt.anchorMin = new Vector2(0.5f, 0.5f);
            eqRt.anchorMax = new Vector2(0.5f, 0.5f);
            eqRt.pivot = new Vector2(0.5f, 0.5f);
            eqRt.anchoredPosition = new Vector2(0f, 212f);
            eqRt.sizeDelta = new Vector2(772f, 32f);
            var eqImg = eqCard.AddComponent<Image>();
            eqImg.sprite = ProceduralUiSprites.GetRoundedRect(10);
            eqImg.type = Image.Type.Sliced;
            eqImg.color = RecessedPanelColor;
            eqImg.raycastTarget = false;
            _equipmentText = CreateText(eqCard.transform, "Equipment", string.Empty, Vector2.zero, new Vector2(744f, 24f), 12, font, new Color(0.86f, 0.92f, 0.98f), FontStyle.Normal, TextAnchor.MiddleCenter);

            // Mochila column header + 4-column GridLayoutGroup scroll view
            _bagTitleText = CreateText(panelGo.transform, "BagColumnTitle", Loc("inventory_bag_title", "MOCHILA"), new Vector2(-194f, 178f), new Vector2(GridWidthPx, 22f), 13, font, AmberAccentColor, FontStyle.Bold, TextAnchor.MiddleLeft);
            _bagTitleRt = _bagTitleText.rectTransform;
            _bagContainer = CreateGridScrollColumn(panelGo.transform, "BagScroll", new Vector2(-194f, 162f), new Vector2(GridWidthPx, 274f), font, out _bagScrollRt, out _bagScrollRect, out _bagMoreHint);

            // Carpa column (only shown when _isTentMode)
            var stashGo = new GameObject("StashColumn", typeof(RectTransform));
            stashGo.layer = panelGo.layer;
            stashGo.transform.SetParent(panelGo.transform, false);
            _stashColumn = stashGo;
            var stashRt = stashGo.GetComponent<RectTransform>();
            stashRt.anchorMin = new Vector2(0.5f, 0.5f);
            stashRt.anchorMax = new Vector2(0.5f, 0.5f);
            stashRt.pivot = new Vector2(0.5f, 0.5f);
            stashRt.anchoredPosition = Vector2.zero;
            stashRt.sizeDelta = new Vector2(820f, 572f);

            _stashTitleText = CreateText(stashGo.transform, "StashTitle", Loc("inventory_tent_title", "CARPA"), new Vector2(194f, 178f), new Vector2(GridWidthPx, 22f), 13, font, AmberAccentColor, FontStyle.Bold, TextAnchor.MiddleLeft);
            _stashContainer = CreateGridScrollColumn(stashGo.transform, "StashScroll", new Vector2(194f, 162f), new Vector2(GridWidthPx, 270f), font, out _stashScrollRt, out _stashScrollRect, out _stashMoreHint);

            var cashGo = new GameObject("CashButtons", typeof(RectTransform));
            cashGo.layer = panelGo.layer;
            cashGo.transform.SetParent(stashGo.transform, false);
            _cashContainer = cashGo.GetComponent<RectTransform>();
            _cashContainer.anchorMin = new Vector2(0.5f, 0.5f);
            _cashContainer.anchorMax = new Vector2(0.5f, 0.5f);
            _cashContainer.pivot = new Vector2(0.5f, 0.5f);
            _cashContainer.anchoredPosition = new Vector2(194f, -132f);
            _cashContainer.sizeDelta = new Vector2(GridWidthPx, 32f);

            // Bottom Detail & Action Bar
            var detailGo = new GameObject("DetailBar", typeof(RectTransform));
            detailGo.layer = panelGo.layer;
            detailGo.transform.SetParent(panelGo.transform, false);
            var detailRt = detailGo.GetComponent<RectTransform>();
            detailRt.anchorMin = new Vector2(0.5f, 0f);
            detailRt.anchorMax = new Vector2(0.5f, 0f);
            detailRt.pivot = new Vector2(0.5f, 0f);
            detailRt.anchoredPosition = new Vector2(0f, 18f);
            detailRt.sizeDelta = new Vector2(772f, 102f);
            var detailImg = detailGo.AddComponent<Image>();
            detailImg.sprite = ProceduralUiSprites.GetRoundedRect(14);
            detailImg.type = Image.Type.Sliced;
            detailImg.color = RecessedPanelColor;
            detailImg.raycastTarget = false;

            // Detail icon frame
            var iconFrame = new GameObject("DetailIconFrame", typeof(RectTransform));
            iconFrame.layer = detailGo.layer;
            iconFrame.transform.SetParent(detailGo.transform, false);
            var ifrt = iconFrame.GetComponent<RectTransform>();
            ifrt.anchorMin = new Vector2(0f, 0.5f);
            ifrt.anchorMax = new Vector2(0f, 0.5f);
            ifrt.pivot = new Vector2(0f, 0.5f);
            ifrt.anchoredPosition = new Vector2(16f, 0f);
            ifrt.sizeDelta = new Vector2(64f, 64f);
            var ifImg = iconFrame.AddComponent<Image>();
            ifImg.sprite = ProceduralUiSprites.GetSlotFrameSprite();
            ifImg.type = Image.Type.Sliced;
            ifImg.color = SlotNormalFrameColor;
            ifImg.raycastTarget = false;

            var dIconGo = new GameObject("DetailIcon", typeof(RectTransform));
            dIconGo.layer = iconFrame.layer;
            dIconGo.transform.SetParent(iconFrame.transform, false);
            var dirt = dIconGo.GetComponent<RectTransform>();
            dirt.anchorMin = new Vector2(0.5f, 0.5f);
            dirt.anchorMax = new Vector2(0.5f, 0.5f);
            dirt.pivot = new Vector2(0.5f, 0.5f);
            dirt.anchoredPosition = Vector2.zero;
            dirt.sizeDelta = new Vector2(38f, 38f);
            _detailIconImage = dIconGo.AddComponent<Image>();
            _detailIconImage.preserveAspect = true;
            _detailIconImage.raycastTarget = false;
            _detailIconImage.enabled = false;

            _detailNameText = CreateText(detailGo.transform, "DetailName", Loc("inventory_select_slot", "Seleccioná un slot"), new Vector2(-130f, 16f), new Vector2(340f, 28f), 16, font, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            _detailMetaText = CreateText(detailGo.transform, "DetailMeta", string.Empty, new Vector2(-130f, -14f), new Vector2(340f, 26f), 12, font, new Color(0.68f, 0.77f, 0.88f), FontStyle.Normal, TextAnchor.MiddleLeft);

            var actionsGo = new GameObject("DetailActions", typeof(RectTransform));
            actionsGo.layer = detailGo.layer;
            actionsGo.transform.SetParent(detailGo.transform, false);
            _detailActionsRoot = actionsGo.GetComponent<RectTransform>();
            _detailActionsRoot.anchorMin = new Vector2(1f, 0.5f);
            _detailActionsRoot.anchorMax = new Vector2(1f, 0.5f);
            _detailActionsRoot.pivot = new Vector2(1f, 0.5f);
            _detailActionsRoot.anchoredPosition = new Vector2(-16f, 0f);
            _detailActionsRoot.sizeDelta = new Vector2(320f, 74f);

            _panelRoot.gameObject.SetActive(false);
        }

        private static RectTransform CreateGridScrollColumn(
            Transform parent,
            string name,
            Vector2 topCenterPos,
            Vector2 size,
            Font font,
            out RectTransform scrollRt,
            out ScrollRect scrollOut,
            out GameObject moreHintOut)
        {
            var vpGo = new GameObject(name, typeof(RectTransform));
            vpGo.layer = parent.gameObject.layer;
            vpGo.transform.SetParent(parent, false);
            var vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(0.5f, 0.5f);
            vpRt.anchorMax = new Vector2(0.5f, 0.5f);
            vpRt.pivot = new Vector2(0.5f, 1f);
            vpRt.anchoredPosition = topCenterPos;
            vpRt.sizeDelta = size;
            scrollRt = vpRt;

            var vpImg = vpGo.AddComponent<Image>();
            vpImg.sprite = ProceduralUiSprites.GetRoundedRect(14);
            vpImg.type = Image.Type.Sliced;
            vpImg.color = RecessedPanelColor;
            vpGo.AddComponent<RectMask2D>();
            var scroll = vpGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 26f;
            scroll.viewport = vpRt;
            scrollOut = scroll;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.layer = vpGo.layer;
            contentGo.transform.SetParent(vpGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, size.y);

            var grid = contentGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(SlotSizePx, SlotSizePx);
            grid.spacing = new Vector2(SlotSpacingPx, SlotSpacingPx);
            grid.padding = new RectOffset(10, 10, 10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;

            scroll.content = contentRt;

            // Thin stylized amber vertical scrollbar
            var sbGo = new GameObject("VerticalScrollbar", typeof(RectTransform));
            sbGo.layer = vpGo.layer;
            sbGo.transform.SetParent(vpGo.transform, false);
            var sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-7f, 8f);
            sbRt.offsetMax = new Vector2(-2f, -8f);
            var sbBg = sbGo.AddComponent<Image>();
            sbBg.sprite = ProceduralUiSprites.GetRoundedRect(4);
            sbBg.type = Image.Type.Sliced;
            sbBg.color = new Color(0.10f, 0.13f, 0.19f, 0.45f);

            var slideGo = new GameObject("SlidingArea", typeof(RectTransform));
            slideGo.layer = sbGo.layer;
            slideGo.transform.SetParent(sbGo.transform, false);
            var slideRt = slideGo.GetComponent<RectTransform>();
            slideRt.anchorMin = Vector2.zero;
            slideRt.anchorMax = Vector2.one;
            slideRt.offsetMin = Vector2.zero;
            slideRt.offsetMax = Vector2.zero;

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.layer = slideGo.layer;
            handleGo.transform.SetParent(slideGo.transform, false);
            var handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            var handleImg = handleGo.AddComponent<Image>();
            handleImg.sprite = ProceduralUiSprites.GetRoundedRect(4);
            handleImg.type = Image.Type.Sliced;
            handleImg.color = new Color(0.95f, 0.72f, 0.16f, 0.65f);

            var scrollbar = sbGo.AddComponent<Scrollbar>();
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handleImg;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.verticalScrollbarSpacing = 2f;

            // Subtle "↓ más" pill shown only when content overflows below the viewport
            var hintGo = new GameObject("ScrollMoreHint", typeof(RectTransform));
            hintGo.layer = vpGo.layer;
            hintGo.transform.SetParent(vpGo.transform, false);
            var hintRt = hintGo.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0.5f, 0f);
            hintRt.anchorMax = new Vector2(0.5f, 0f);
            hintRt.pivot = new Vector2(0.5f, 0f);
            hintRt.anchoredPosition = new Vector2(0f, 4f);
            hintRt.sizeDelta = new Vector2(62f, 16f);
            var hintBg = hintGo.AddComponent<Image>();
            hintBg.sprite = ProceduralUiSprites.GetRoundedRect(8);
            hintBg.type = Image.Type.Sliced;
            hintBg.color = new Color(0.078f, 0.098f, 0.137f, 0.90f);
            hintBg.raycastTarget = false;

            var hintTxtGo = new GameObject("Text", typeof(RectTransform));
            hintTxtGo.layer = hintGo.layer;
            hintTxtGo.transform.SetParent(hintGo.transform, false);
            var htRt = hintTxtGo.GetComponent<RectTransform>();
            htRt.anchorMin = Vector2.zero;
            htRt.anchorMax = Vector2.one;
            htRt.offsetMin = Vector2.zero;
            htRt.offsetMax = Vector2.zero;
            var hintTxt = hintTxtGo.AddComponent<Text>();
            hintTxt.font = font;
            hintTxt.fontSize = 10;
            hintTxt.fontStyle = FontStyle.Bold;
            hintTxt.alignment = TextAnchor.MiddleCenter;
            hintTxt.color = AmberAccentColor;
            hintTxt.raycastTarget = false;
            hintTxt.text = LocStatic("inventory_scroll_more", "↓ más");
            hintGo.SetActive(false);
            moreHintOut = hintGo;

            scroll.onValueChanged.AddListener(_ => UpdateScrollMoreHint(scroll, vpRt, contentRt, hintGo));
            return contentRt;
        }

        private static void UpdateScrollMoreHint(ScrollRect scroll, RectTransform vpRt, RectTransform contentRt, GameObject hintGo)
        {
            if (hintGo == null || vpRt == null || contentRt == null) return;
            float vpHeight = vpRt.sizeDelta.y > 0f ? vpRt.sizeDelta.y : vpRt.rect.height;
            bool overflows = contentRt.sizeDelta.y > vpHeight + 1f;
            bool notAtBottom = scroll == null || scroll.verticalNormalizedPosition > 0.02f;
            hintGo.SetActive(overflows && notAtBottom);
        }

        private void RefreshUi()
        {
            if (!_built) return;
            _titleText.text = Loc(_isTentMode ? "inventory_tent_title" : "inventory_title");
            if (_bagTitleText != null) _bagTitleText.text = Loc("inventory_bag_title", "MOCHILA");
            if (_closeButton != null && _closeButton.GetComponentInChildren<Text>() != null)
                _closeButton.GetComponentInChildren<Text>().text = Loc("inventory_close", "Cerrar [Esc]");
            _equipmentText.text = BuildEquipmentSummary();
            _stashColumn.SetActive(_isTentMode);
            SetScrollHintText(_bagMoreHint);
            SetScrollHintText(_stashMoreHint);

            // Center bag grid cleanly when tent stash is closed
            float bagX = _isTentMode ? -194f : 0f;
            if (_bagScrollRt != null) _bagScrollRt.anchoredPosition = new Vector2(bagX, 162f);
            if (_bagTitleRt != null) _bagTitleRt.anchoredPosition = new Vector2(bagX, 178f);

            // Rebuild bag slots
            ClearChildren(_bagContainer);
            var shownEquippedGear = new HashSet<GearSlot>();
            int bagCount = _bag != null ? _bag.Slots.Count : 0;
            for (int i = 0; i < bagCount; i++)
            {
                var slot = _bag.Slots[i];
                bool selected = _selectedBagSlotIndex == i;
                bool equipped = !IsSlotEmpty(slot) && IsBagSlotEquipped(i, slot.Item);
                if (equipped && slot.Item.GearSlot != GearSlot.None && !shownEquippedGear.Add(slot.Item.GearSlot))
                {
                    equipped = false;
                }
                int captured = i;
                BuildSquareSlot(_bagContainer, $"BagSlot_{i}", i, slot, selected, equipped, () => SelectBagSlot(captured));
            }
            UpdateGridContentHeight(_bagContainer, bagCount, 274f);
            UpdateScrollMoreHint(_bagScrollRect, _bagScrollRt, _bagContainer, _bagMoreHint);

            // Rebuild stash slots & cash controls when in tent mode
            if (_isTentMode)
            {
                if (_stashTitleText != null && _stash != null && _wallet != null)
                {
                    _stashTitleText.text = Format(Loc("inventory_stash_header", "CARPA · ${0}  |  MANO · ${1}"), _stash.StoredCash, _wallet.Balance);
                }
                else if (_stashTitleText != null)
                {
                    _stashTitleText.text = Loc("inventory_tent_title", "CARPA");
                }

                ClearChildren(_stashContainer);
                int stashCount = _stash != null ? _stash.Items.Slots.Count : 0;
                for (int i = 0; i < stashCount; i++)
                {
                    var slot = _stash.Items.Slots[i];
                    bool selected = _selectedStashSlotIndex == i;
                    int captured = i;
                    BuildSquareSlot(_stashContainer, $"StashSlot_{i}", i, slot, selected, false, () => SelectStashSlot(captured));
                }
                UpdateGridContentHeight(_stashContainer, stashCount, 270f);
                UpdateScrollMoreHint(_stashScrollRect, _stashScrollRt, _stashContainer, _stashMoreHint);

                ClearChildren(_cashContainer);
                if (_stash != null && _wallet != null)
                {
                    CreateActionButton(_cashContainer, "Deposit10", "+$10", new Vector2(-132f, 0f), new Vector2(78f, 30f), () => DepositCash(10), new Color(0.16f, 0.44f, 0.27f, 0.98f), 12);
                    CreateActionButton(_cashContainer, "Deposit50", "+$50", new Vector2(-44f, 0f), new Vector2(78f, 30f), () => DepositCash(50), new Color(0.16f, 0.44f, 0.27f, 0.98f), 12);
                    CreateActionButton(_cashContainer, "Withdraw10", "-$10", new Vector2(44f, 0f), new Vector2(78f, 30f), () => WithdrawCash(10), new Color(0.50f, 0.35f, 0.12f, 0.98f), 12);
                    CreateActionButton(_cashContainer, "Withdraw50", "-$50", new Vector2(132f, 0f), new Vector2(78f, 30f), () => WithdrawCash(50), new Color(0.50f, 0.35f, 0.12f, 0.98f), 12);
                }
            }
            else
            {
                ClearChildren(_cashContainer);
            }

            RefreshDetailBar();
        }

        private void RefreshDetailBar()
        {
            if (_detailNameText == null || _detailMetaText == null || _detailActionsRoot == null) return;
            ClearChildren(_detailActionsRoot);

            InventorySlot selectedSlot = null;
            bool isStashSelection = false;
            int selectedIndex = -1;

            if (_isTentMode && _selectedStashSlotIndex >= 0 && _stash != null && _selectedStashSlotIndex < _stash.Items.Slots.Count)
            {
                selectedSlot = _stash.Items.Slots[_selectedStashSlotIndex];
                isStashSelection = true;
                selectedIndex = _selectedStashSlotIndex;
            }
            else if (_selectedBagSlotIndex >= 0 && _bag != null && _selectedBagSlotIndex < _bag.Slots.Count)
            {
                selectedSlot = _bag.Slots[_selectedBagSlotIndex];
                selectedIndex = _selectedBagSlotIndex;
            }

            if (IsSlotEmpty(selectedSlot))
            {
                _detailIconImage.enabled = false;
                _detailNameText.text = Loc("inventory_select_slot", "Seleccioná un slot");
                _detailMetaText.text = Loc("inventory_empty", "(vacío)");
                return;
            }

            var item = selectedSlot.Item;
            string catKey = ProceduralUiSprites.ResolveItemCategoryKey(item);
            _detailIconImage.sprite = item.Icon != null ? item.Icon : ProceduralUiSprites.GetItemCategoryIcon(catKey);
            _detailIconImage.color = item.Icon != null ? Color.white : ProceduralUiSprites.GetItemCategoryColor(catKey);
            _detailIconImage.enabled = true;

            _detailNameText.text = ShortItemName(item);
            string origin = isStashSelection ? Loc("inventory_tent_title", "CARPA") : Format(Loc("inventory_slot_origin", "SLOT {0}"), selectedIndex + 1);
            string category = CategoryLabel(catKey);
            string state = item.IsStolenGoods
                ? Loc("inventory_state_stolen", "ROBADO")
                : (!isStashSelection && IsBagSlotEquipped(selectedIndex, item)
                    ? Loc("inventory_state_equipped", "EQUIPADO")
                    : Loc("inventory_state_legal", "LEGAL"));
            _detailMetaText.text = Format(Loc("inventory_item_meta", "{0} · {1} · x{2} · {3}"), origin, category, selectedSlot.Count, state);

            if (isStashSelection)
            {
                int captured = selectedIndex;
                CreateActionButton(_detailActionsRoot, "TakeBtn", Loc("inventory_take_from_tent", "Retirar"), new Vector2(88f, 0f), new Vector2(126f, 40f), () => MoveFromTent(captured), new Color(0.20f, 0.39f, 0.62f, 0.98f), 13);
            }
            else
            {
                int captured = selectedIndex;
                string useLabel = item is ConsumableItemSO ? Loc("inventory_use", "Usar") : Loc("inventory_equip", "Equipar");
                string dropLabel = Loc("inventory_drop", "Tirar");
                if (_isTentMode && _stash != null)
                {
                    CreateActionButton(_detailActionsRoot, "UseBtn", useLabel, new Vector2(-104f, 0f), new Vector2(96f, 40f), () => UseSlot(captured), new Color(0.16f, 0.46f, 0.28f, 0.98f), 12);
                    CreateActionButton(_detailActionsRoot, "DropBtn", dropLabel, new Vector2(0f, 0f), new Vector2(92f, 40f), () => DropSlot(captured), new Color(0.52f, 0.17f, 0.18f, 0.98f), 12);
                    CreateActionButton(_detailActionsRoot, "StoreBtn", Loc("inventory_move_to_tent", "Guardar en carpa"), new Vector2(104f, 0f), new Vector2(98f, 40f), () => MoveToTent(captured), new Color(0.56f, 0.38f, 0.12f, 0.98f), 12);
                }
                else
                {
                    CreateActionButton(_detailActionsRoot, "UseBtn", useLabel, new Vector2(-58f, 0f), new Vector2(126f, 40f), () => UseSlot(captured), new Color(0.16f, 0.46f, 0.28f, 0.98f), 12);
                    CreateActionButton(_detailActionsRoot, "DropBtn", dropLabel, new Vector2(88f, 0f), new Vector2(114f, 40f), () => DropSlot(captured), new Color(0.52f, 0.17f, 0.18f, 0.98f), 12);
                }
            }
        }

        private void BuildSquareSlot(
            Transform parent,
            string name,
            int slotIndex,
            InventorySlot slot,
            bool selected,
            bool equipped,
            System.Action onClick)
        {
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bool empty = IsSlotEmpty(slot);
            ItemSO item = empty ? null : slot.Item;
            bool stolen = item != null && item.IsStolenGoods;

            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            // Outer frame image
            var frameImg = go.AddComponent<Image>();
            frameImg.sprite = ProceduralUiSprites.GetSlotFrameSprite();
            frameImg.type = Image.Type.Sliced;
            if (selected) frameImg.color = AmberAccentColor;
            else if (stolen) frameImg.color = SlotStolenFrameColor;
            else if (equipped) frameImg.color = SlotEquippedFrameColor;
            else if (empty) frameImg.color = SlotEmptyFrameColor;
            else frameImg.color = SlotNormalFrameColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = frameImg;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            // Inner recessed dark fill
            var innerGo = new GameObject("InnerFill", typeof(RectTransform));
            innerGo.layer = go.layer;
            innerGo.transform.SetParent(go.transform, false);
            var irt = innerGo.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(2.5f, 2.5f);
            irt.offsetMax = new Vector2(-2.5f, -2.5f);
            var innerImg = innerGo.AddComponent<Image>();
            innerImg.sprite = ProceduralUiSprites.GetRoundedRect(10);
            innerImg.type = Image.Type.Sliced;
            innerImg.color = empty ? new Color(0.058f, 0.072f, 0.100f, 0.65f) : (selected ? new Color(0.11f, 0.125f, 0.155f, 0.98f) : RecessedPanelColor);
            innerImg.raycastTarget = false;

            // Slot number top-left
            var numGo = new GameObject("SlotNum", typeof(RectTransform));
            numGo.layer = go.layer;
            numGo.transform.SetParent(go.transform, false);
            var nrt = numGo.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(0f, 1f);
            nrt.pivot = new Vector2(0f, 1f);
            nrt.anchoredPosition = new Vector2(5f, -3f);
            nrt.sizeDelta = new Vector2(20f, 14f);
            var numTxt = numGo.AddComponent<Text>();
            numTxt.font = font;
            numTxt.fontSize = 10;
            numTxt.fontStyle = FontStyle.Bold;
            numTxt.alignment = TextAnchor.UpperLeft;
            numTxt.color = selected ? AmberAccentColor : new Color(0.54f, 0.62f, 0.74f, 0.85f);
            numTxt.raycastTarget = false;
            numTxt.text = (slotIndex + 1).ToString();

            if (empty) return;

            // Top-right badge for stolen / equipped
            if (stolen || equipped)
            {
                var tagGo = new GameObject("StateTag", typeof(RectTransform));
                tagGo.layer = go.layer;
                tagGo.transform.SetParent(go.transform, false);
                var trt = tagGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(1f, 1f);
                trt.anchorMax = new Vector2(1f, 1f);
                trt.pivot = new Vector2(1f, 1f);
                trt.anchoredPosition = new Vector2(-4f, -3f);
                trt.sizeDelta = new Vector2(24f, 14f);
                var tagImg = tagGo.AddComponent<Image>();
                tagImg.sprite = ProceduralUiSprites.GetRoundedRect(5);
                tagImg.type = Image.Type.Sliced;
                tagImg.color = stolen ? new Color(0.76f, 0.16f, 0.14f, 0.96f) : new Color(0.88f, 0.66f, 0.16f, 0.96f);
                tagImg.raycastTarget = false;

                var ttGo = new GameObject("TagText", typeof(RectTransform));
                ttGo.layer = tagGo.layer;
                ttGo.transform.SetParent(tagGo.transform, false);
                var ttrt = ttGo.GetComponent<RectTransform>();
                ttrt.anchorMin = Vector2.zero;
                ttrt.anchorMax = Vector2.one;
                ttrt.offsetMin = Vector2.zero;
                ttrt.offsetMax = Vector2.zero;
                var tt = ttGo.AddComponent<Text>();
                tt.font = font;
                tt.fontSize = 10;
                tt.fontStyle = FontStyle.Bold;
                tt.alignment = TextAnchor.MiddleCenter;
                tt.color = stolen ? Color.white : new Color(0.08f, 0.09f, 0.12f, 1f);
                tt.raycastTarget = false;
                tt.text = stolen ? "!" : "EQ";
            }

            // Category icon center
            string catKey = ProceduralUiSprites.ResolveItemCategoryKey(item);
            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.layer = go.layer;
            iconGo.transform.SetParent(go.transform, false);
            var iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 8f);
            iconRt.sizeDelta = new Vector2(26f, 26f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = item.Icon != null ? item.Icon : ProceduralUiSprites.GetItemCategoryIcon(catKey);
            iconImg.color = item.Icon != null ? Color.white : ProceduralUiSprites.GetItemCategoryColor(catKey);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // Short name bottom-center
            var nameGo = new GameObject("ItemName", typeof(RectTransform));
            nameGo.layer = go.layer;
            nameGo.transform.SetParent(go.transform, false);
            var nart = nameGo.GetComponent<RectTransform>();
            nart.anchorMin = new Vector2(0f, 0f);
            nart.anchorMax = new Vector2(1f, 0f);
            nart.pivot = new Vector2(0.5f, 0f);
            nart.anchoredPosition = new Vector2(0f, 3f);
            nart.sizeDelta = new Vector2(-8f, 16f);
            var nameTxt = nameGo.AddComponent<Text>();
            nameTxt.font = font;
            nameTxt.fontSize = 10;
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.color = new Color(0.92f, 0.95f, 0.99f, 0.96f);
            nameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            nameTxt.verticalOverflow = VerticalWrapMode.Truncate;
            nameTxt.raycastTarget = false;
            nameTxt.text = Truncate(ShortItemName(item), 11);

            // Quantity pill bottom-right (above caption bar to avoid overlap)
            var qtyGo = new GameObject("QtyPill", typeof(RectTransform));
            qtyGo.layer = go.layer;
            qtyGo.transform.SetParent(go.transform, false);
            var qrt = qtyGo.GetComponent<RectTransform>();
            qrt.anchorMin = new Vector2(1f, 0f);
            qrt.anchorMax = new Vector2(1f, 0f);
            qrt.pivot = new Vector2(1f, 0f);
            qrt.anchoredPosition = new Vector2(-3f, 19f);
            qrt.sizeDelta = new Vector2(26f, 15f);
            var qImg = qtyGo.AddComponent<Image>();
            qImg.sprite = ProceduralUiSprites.GetRoundedRect(6);
            qImg.type = Image.Type.Sliced;
            qImg.color = new Color(0.14f, 0.17f, 0.24f, 0.95f);
            qImg.raycastTarget = false;

            var qtGo = new GameObject("QtyText", typeof(RectTransform));
            qtGo.layer = qtyGo.layer;
            qtGo.transform.SetParent(qtyGo.transform, false);
            var qtrt = qtGo.GetComponent<RectTransform>();
            qtrt.anchorMin = Vector2.zero;
            qtrt.anchorMax = Vector2.one;
            qtrt.offsetMin = Vector2.zero;
            qtrt.offsetMax = Vector2.zero;
            var qt = qtGo.AddComponent<Text>();
            qt.font = font;
            qt.fontSize = 10;
            qt.fontStyle = FontStyle.Bold;
            qt.alignment = TextAnchor.MiddleCenter;
            qt.color = AmberAccentColor;
            qt.raycastTarget = false;
            qt.text = $"x{slot.Count}";
        }

        private static void UpdateGridContentHeight(RectTransform content, int slotCount, float minHeight)
        {
            if (content == null) return;
            int rows = Mathf.Max(1, Mathf.CeilToInt(slotCount / (float)GridColumns));
            float h = 20f + rows * SlotSizePx + Mathf.Max(0, rows - 1) * SlotSpacingPx;
            content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(minHeight, h));
        }

        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s ?? string.Empty;
            return s.Substring(0, maxLen - 1) + "…";
        }

        private string ShortItemName(ItemSO item)
        {
            if (item == null) return string.Empty;
            try
            {
                if (item.DisplayName != null && !item.DisplayName.IsEmpty)
                {
                    string loc = item.DisplayName.GetLocalizedString();
                    if (!string.IsNullOrEmpty(loc)) return loc;
                }
            }
            catch { }
            if (!string.IsNullOrEmpty(item.Id))
            {
                var locale = _locale != null ? _locale : CoreServices.LocaleService;
                if (locale != null)
                {
                    string key = item.Id.StartsWith("item_") ? item.Id : "item_" + item.Id;
                    string localized = locale.GetString("Items_Strings", key);
                    if (!string.IsNullOrEmpty(localized) && !localized.StartsWith("[")) return localized;
                }
            }
            return item.Id;
        }

        private string BuildEquipmentSummary()
        {
            string weaponName = _equipment != null && _equipment.HasWeaponEquipped && _equipment.GetEquippedWeapon() != null
                ? ShortItemName(_equipment.GetEquippedWeapon())
                : Loc("inventory_empty", "(vacío)");
            string maskState = _equipment != null && _equipment.IsMasked ? Loc("hud_mask_on", "Máscara") : Loc("inventory_empty", "(vacío)");
            string lockpick = _equipment != null && _equipment.IsLockpickActive ? "ON" : "-";
            return $"{Loc("inventory_equipment", "EQUIPO")}  |  {Loc("hud_weapon_active", "ARMA")}: {weaponName}  |  {Loc("inventory_mask_label", "Máscara")}: {maskState}  |  {Loc("inventory_lockpick_label", "Ganzúa")}: {lockpick}";
        }

        private Button CreateActionButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            System.Action onClick,
            Color? bgColor = null,
            int fontSize = 12)
        {
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.sprite = ProceduralUiSprites.GetRoundedRect(10);
            image.type = Image.Type.Sliced;
            image.color = bgColor ?? new Color(0.18f, 0.22f, 0.30f, 0.96f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.layer = go.layer;
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            return button;
        }

        private static void CreateTapeStrip(Transform parent, string name, Vector2 anchor, Vector2 pos, float angleDeg, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(82f, 20f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralUiSprites.GetDuctTapeSprite();
            img.color = color;
            img.raycastTarget = false;
        }

        private static Text CreateText(
            Transform parent,
            string name,
            string content,
            Vector2 anchoredPos,
            Vector2 size,
            int fontSize,
            Font font,
            Color color,
            FontStyle style = FontStyle.Normal,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    child.transform.SetParent(null, false);
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        private GameObject CreateModalBackdrop()
        {
            var go = new GameObject("InventoryModalBackdrop", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.55f);
            img.raycastTarget = true;
            go.SetActive(false);
            return go;
        }

        private void SetScrollHintText(GameObject hintGo)
        {
            if (hintGo == null) return;
            var txt = hintGo.GetComponentInChildren<Text>(true);
            if (txt != null) txt.text = Loc("inventory_scroll_more", "↓ más");
        }

        private string CategoryLabel(string categoryKey)
        {
            switch ((categoryKey ?? "misc").Trim().ToLowerInvariant())
            {
                case "consumable": return Loc("item_category_consumable", "CONSUMIBLE");
                case "weapon": return Loc("item_category_weapon", "ARMA");
                case "mask": return Loc("item_category_mask", "MÁSCARA");
                case "lockpick": return Loc("item_category_lockpick", "GANZÚA");
                case "loot": return Loc("item_category_loot", "BOTÍN");
                case "gear": return Loc("item_category_gear", "EQUIPO");
                default: return Loc("item_category_misc", "VARIOS");
            }
        }

        private string Format(string pattern, params object[] args)
        {
            try
            {
                return string.Format(pattern, args);
            }
            catch
            {
                return pattern;
            }
        }

        private static string LocStatic(string key, string fallback)
        {
            var locale = CoreServices.LocaleService;
            if (locale == null) return fallback;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? fallback : value;
        }

        private string Loc(string key, string fallback = null)
        {
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            if (locale == null) return fallback ?? key;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? (fallback ?? key) : value;
        }
    }
}
