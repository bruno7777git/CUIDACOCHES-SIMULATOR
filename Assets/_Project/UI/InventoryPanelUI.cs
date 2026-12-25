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
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Inventory and tent-stash overlay (opened with I or from the tent). Lists hotbar slots
    /// with use/drop/store actions, shows equipped gear and transfers items/cash with the stash.
    /// </summary>
    public class InventoryPanelUI : MonoBehaviour
    {
        [SerializeField] private Font uiFont;
        [SerializeField] private InputActionAsset inputActions;

        private RectTransform _panelRoot;
        private RectTransform _bagContainer;
        private RectTransform _stashContainer;
        private GameObject _stashColumn;
        private RectTransform _cashContainer;
        private Text _titleText;
        private Text _equipmentText;
        private Text _stashTitleText;
        private bool _built;
        private bool _isOpen;
        private bool _isTentMode;
        private InventoryBag _bag;
        private PlayerEquipmentState _equipment;
        private TentStash _stash;
        private WalletSystem _wallet;
        private SurvivalRuntime _survival;
        private LocaleService _locale;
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
        }

        public void SetLocaleService(LocaleService locale)
        {
            _locale = locale;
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
                    if (Application.isPlaying && _fps == null) _fps = FindFirstObjectByType<FirstPersonController>();
                    if (_fps != null && _fps.IsMovementLocked) return;
                    Open(IsNearPitchedTent());
                }
            }
            if (_isOpen && ((_closeAction != null && _closeAction.WasPressedThisFrame()) ||
                            (_pauseAction != null && _pauseAction.WasPressedThisFrame()) ||
                            (_isTentMode && Application.isPlaying && !IsNearPitchedTent(6f))))
            {
                Close();
            }
        }

        public bool IsNearPitchedTent(float maxDistance = 3.5f)
        {
            if (_stash == null) return false;
            Transform anchor = _fps != null ? _fps.transform : (_survival != null ? _survival.transform : null);
            if (anchor == null) return false;
            var spots = FindObjectsByType<SleepSpotInteractable>(FindObjectsSortMode.None);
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
            if (inputActions == null) BindInput(null);
            EnsureBuilt();
            if (!_subscribed)
            {
                _subscribed = true;
                EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
            }
            _isOpen = true;
            _isTentMode = includeTentStash;
            if (Application.isPlaying && _fps == null) _fps = FindFirstObjectByType<FirstPersonController>();
            if (_fps != null)
            {
                _savedMovementLocked = _fps.IsMovementLocked;
                _savedPauseSuppressed = _fps.IsPauseSuppressed;
                _fps.SetMovementLocked(true);
                _fps.SetPauseSuppressed(true);
            }
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(true);
            RefreshUi();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
            if (_fps != null)
            {
                _fps.SetPauseSuppressed(_savedPauseSuppressed);
                _fps.SetMovementLocked(_savedMovementLocked);
            }
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            if (_isOpen) RefreshUi();
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                _subscribed = false;
                EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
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

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var panelGo = new GameObject("InventoryPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(transform, false);
            panelGo.transform.SetAsLastSibling();
            _panelRoot = panelGo.GetComponent<RectTransform>();
            _panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRoot.pivot = new Vector2(0.5f, 0.5f);
            _panelRoot.anchoredPosition = Vector2.zero;
            _panelRoot.sizeDelta = new Vector2(760f, 460f);
            var bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.12f, 0.95f);

            _titleText = CreateText(panelGo.transform, "Title", string.Empty, new Vector2(0f, 205f), new Vector2(400f, 30f), 22, font, new Color(1f, 0.85f, 0.25f));
            _equipmentText = CreateText(panelGo.transform, "Equipment", string.Empty, new Vector2(0f, 170f), new Vector2(720f, 26f), 14, font, new Color(0.88f, 0.92f, 0.97f));

            CreateText(panelGo.transform, "BagColumnTitle", "MOCHILA", new Vector2(-190f, 135f), new Vector2(320f, 22f), 15, font, new Color(0.95f, 0.72f, 0.16f));
            var bagContainerGo = new GameObject("BagRows", typeof(RectTransform));
            bagContainerGo.layer = panelGo.layer;
            bagContainerGo.transform.SetParent(panelGo.transform, false);
            _bagContainer = bagContainerGo.GetComponent<RectTransform>();
            _bagContainer.anchorMin = new Vector2(0.5f, 0.5f);
            _bagContainer.anchorMax = new Vector2(0.5f, 0.5f);
            _bagContainer.pivot = new Vector2(0.5f, 1f);
            _bagContainer.anchoredPosition = new Vector2(-190f, 120f);
            _bagContainer.sizeDelta = new Vector2(340f, 220f);

            var stashGo = new GameObject("StashColumn", typeof(RectTransform));
            stashGo.layer = panelGo.layer;
            stashGo.transform.SetParent(panelGo.transform, false);
            _stashColumn = stashGo;
            var stashRt = stashGo.GetComponent<RectTransform>();
            stashRt.anchorMin = new Vector2(0.5f, 0.5f);
            stashRt.anchorMax = new Vector2(0.5f, 0.5f);
            stashRt.pivot = new Vector2(0.5f, 0.5f);
            stashRt.anchoredPosition = Vector2.zero;
            stashRt.sizeDelta = new Vector2(760f, 460f);
            _stashTitleText = CreateText(stashGo.transform, "StashTitle", "CARPA", new Vector2(190f, 135f), new Vector2(320f, 22f), 15, font, new Color(0.95f, 0.72f, 0.16f));
            var stashContainerGo = new GameObject("StashRows", typeof(RectTransform));
            stashContainerGo.layer = panelGo.layer;
            stashContainerGo.transform.SetParent(stashGo.transform, false);
            _stashContainer = stashContainerGo.GetComponent<RectTransform>();
            _stashContainer.anchorMin = new Vector2(0.5f, 0.5f);
            _stashContainer.anchorMax = new Vector2(0.5f, 0.5f);
            _stashContainer.pivot = new Vector2(0.5f, 1f);
            _stashContainer.anchoredPosition = new Vector2(190f, 120f);
            _stashContainer.sizeDelta = new Vector2(340f, 220f);

            var cashGo = new GameObject("CashButtons", typeof(RectTransform));
            cashGo.layer = panelGo.layer;
            cashGo.transform.SetParent(panelGo.transform, false);
            _cashContainer = cashGo.GetComponent<RectTransform>();
            _cashContainer.anchorMin = new Vector2(0.5f, 0.5f);
            _cashContainer.anchorMax = new Vector2(0.5f, 0.5f);
            _cashContainer.pivot = new Vector2(0.5f, 0f);
            _cashContainer.anchoredPosition = new Vector2(190f, -110f);
            _cashContainer.sizeDelta = new Vector2(340f, 34f);

            _panelRoot.gameObject.SetActive(false);
        }

        private void RefreshUi()
        {
            if (!_built) return;
            _titleText.text = Loc(_isTentMode ? "inventory_tent_title" : "inventory_title");
            _equipmentText.text = BuildEquipmentSummary();
            _stashColumn.SetActive(_isTentMode);

            ClearChildren(_bagContainer);
            int row = 0;
            if (_bag != null)
            {
                for (int i = 0; i < _bag.Slots.Count; i++)
                {
                    var slot = _bag.Slots[i];
                    if (slot == null || slot.Item == null || slot.Count <= 0) continue;
                    BuildBagRow(row, i, slot, row * 32f);
                    row++;
                }
            }
            if (row == 0) CreateRowText(_bagContainer, Loc("inventory_empty"), 0f);

            if (_isTentMode)
            {
                if (_stashTitleText != null && _stash != null && _wallet != null)
                {
                    _stashTitleText.text = $"CARPA · ${_stash.StoredCash}  |  MANO · ${_wallet.Balance}";
                }
                ClearChildren(_stashContainer);
                int stashRow = 0;
                if (_stash != null)
                {
                    for (int i = 0; i < _stash.Items.Slots.Count; i++)
                    {
                        var slot = _stash.Items.Slots[i];
                        if (slot == null || slot.Item == null || slot.Count <= 0) continue;
                        BuildStashRow(stashRow, i, slot, stashRow * 32f);
                        stashRow++;
                    }
                }
                if (stashRow == 0) CreateRowText(_stashContainer, Loc("inventory_empty"), 0f);
                ClearChildren(_cashContainer);
                if (_stash != null && _wallet != null)
                {
                    CreateActionButton(_cashContainer, "DepositCash", Loc("inventory_deposit_cash"), new Vector2(0f, 0f), new Vector2(150f, 28f), () => DepositCash(10));
                    CreateActionButton(_cashContainer, "WithdrawCash", Loc("inventory_withdraw_cash"), new Vector2(160f, 0f), new Vector2(150f, 28f), () => WithdrawCash(10));
                }
            }
            else
            {
                ClearChildren(_cashContainer);
            }
        }

        private string BuildEquipmentSummary()
        {
            string weaponId = _equipment != null && _equipment.HasWeaponEquipped && _equipment.GetEquippedWeapon() != null
                ? _equipment.GetEquippedWeapon().Id
                : Loc("inventory_empty");
            string maskId = _equipment != null && _equipment.IsMasked ? _equipment.EquippedMaskItemId : Loc("inventory_empty");
            string lockpick = _equipment != null && _equipment.IsLockpickActive ? Loc("hud_weapon_active") : Loc("inventory_empty");
            return $"{Loc("inventory_equipment")} · {Loc("hud_weapon_active")}: {weaponId} · {Loc("hud_mask_on")}: {maskId} · Lockpick: {lockpick}";
        }

        private void BuildBagRow(int visualRow, int slotIndex, InventorySlot slot, float y)
        {
            var rowGo = CreateRowRoot(_bagContainer, $"BagRow_{slotIndex}", y, 320f);
            var label = CreateRowText(rowGo.transform, $"{slotIndex + 1}. {slot.Item.Id} x{slot.Count}", 0f);
            label.rectTransform.anchoredPosition = new Vector2(-82f, 0f);
            label.rectTransform.sizeDelta = new Vector2(150f, 26f);
            label.alignment = TextAnchor.MiddleLeft;

            int captured = slotIndex;
            CreateActionButton(rowGo.transform, "Use", Loc("inventory_use"), new Vector2(22f, 0f), new Vector2(48f, 24f), () => UseSlot(captured));
            CreateActionButton(rowGo.transform, "Drop", Loc("inventory_drop"), new Vector2(74f, 0f), new Vector2(48f, 24f), () => DropSlot(captured));
            if (_isTentMode)
            {
                CreateActionButton(rowGo.transform, "Store", Loc("inventory_move_to_tent"), new Vector2(132f, 0f), new Vector2(56f, 24f), () => MoveToTent(captured));
            }
        }

        private void BuildStashRow(int visualRow, int stashSlotIndex, InventorySlot slot, float y)
        {
            var rowGo = CreateRowRoot(_stashContainer, $"StashRow_{stashSlotIndex}", y, 320f);
            var label = CreateRowText(rowGo.transform, $"{slot.Item.Id} x{slot.Count}", 0f);
            label.rectTransform.sizeDelta = new Vector2(200f, 26f);
            label.alignment = TextAnchor.MiddleLeft;
            int captured = stashSlotIndex;
            CreateActionButton(rowGo.transform, "Take", Loc("inventory_take_from_tent"), new Vector2(90f, 0f), new Vector2(96f, 24f), () => MoveFromTent(captured));
        }

        private static RectTransform CreateRowRoot(Transform parent, string name, float y, float width)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(width, 28f);
            return rt;
        }

        private Text CreateRowText(Transform parent, string content, float y)
        {
            Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("RowText", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(320f, 26f);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = 13;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static Button CreateActionButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, System.Action onClick)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            image.color = new Color(0.18f, 0.2f, 0.28f, 0.95f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = 12;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            return button;
        }

        private Text CreateText(Transform parent, string name, string content, Vector2 anchoredPos, Vector2 size, int fontSize, Font font, Color color)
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
            text.alignment = TextAnchor.MiddleCenter;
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

        private string Loc(string key)
        {
            var locale = _locale != null ? _locale : CoreServices.LocaleService;
            if (locale == null) return key;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? key : value;
        }
    }
}
