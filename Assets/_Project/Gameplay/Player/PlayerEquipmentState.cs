using System.Collections.Generic;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Player
{
    /// <summary>
    /// Pure state for the selected hotbar slot, the weapon held in hand and worn gear
    /// (mask, vest, coat, flashlight, rag). Reconciles safely against removals/confiscation.
    /// </summary>
    public sealed class PlayerEquipmentState
    {
        private readonly Dictionary<GearSlot, string> _equippedGearIds = new Dictionary<GearSlot, string>();
        private InventoryBag _bag;
        private ItemSO _equippedWeapon;
        private int _selectedSlotIndex = -1;

        public PlayerEquipmentState(InventoryBag bag = null)
        {
            _bag = bag;
        }

        public int SelectedSlotIndex => _selectedSlotIndex;
        public InventoryBag Bag => _bag;
        public bool HasWeaponEquipped => _equippedWeapon != null;
        public bool IsMasked => _equippedGearIds.ContainsKey(GearSlot.FaceMask);
        public string EquippedMaskItemId => IsMasked ? _equippedGearIds[GearSlot.FaceMask] : string.Empty;
        public int ActiveWeaponHotbarIndex => _equippedWeapon != null ? _selectedSlotIndex : -1;

        public IReadOnlyList<string> EquippedGearIds
        {
            get
            {
                var ids = new List<string>(_equippedGearIds.Count);
                foreach (var kv in _equippedGearIds)
                {
                    if (!string.IsNullOrEmpty(kv.Value)) ids.Add(kv.Value);
                }
                return ids;
            }
        }

        public bool IsLockpickActive
        {
            get
            {
                ItemSO item = GetSelectedSlotItem();
                return item != null && item.Category == ItemCategory.Tool && item.Id == "item_lockpick";
            }
        }

        public ItemSO GetEquippedWeapon() => _equippedWeapon;

        public void SelectHotbarSlot(int index)
        {
            if (_bag == null) return;
            if (index < -1 || index >= _bag.TotalSlots) return;

            _selectedSlotIndex = index;
            ItemSO item = index >= 0 ? _bag.Slots[index].Item : null;
            _equippedWeapon = IsWeaponItem(item) ? item : null;
            EventBus.Publish(new HotbarSelectionChangedEvent(index, item != null ? item.Id : string.Empty));
        }

        public bool ToggleMask()
        {
            if (_bag == null) return false;

            if (IsMasked)
            {
                string previousId = _equippedGearIds[GearSlot.FaceMask];
                _equippedGearIds.Remove(GearSlot.FaceMask);
                EventBus.Publish(new EquipmentChangedEvent(GearSlot.FaceMask, previousId, false));
                return true;
            }

            ItemSO mask = FindGearItem(GearSlot.FaceMask);
            if (mask == null) return false;
            _equippedGearIds[GearSlot.FaceMask] = mask.Id;
            EventBus.Publish(new EquipmentChangedEvent(GearSlot.FaceMask, mask.Id, true));
            return true;
        }

        /// <summary>
        /// Syncs equipped weapon/gear with the current bag contents. Drops references safely when
        /// the selected weapon or the mask was removed, sold or confiscated.
        /// </summary>
        public void ReconcileWithInventory(InventoryBag bag)
        {
            if (bag != null) _bag = bag;
            if (_bag == null)
            {
                _equippedWeapon = null;
                _equippedGearIds.Clear();
                return;
            }

            if (_selectedSlotIndex >= _bag.TotalSlots) _selectedSlotIndex = -1;
            ItemSO selected = GetSelectedSlotItem();
            _equippedWeapon = IsWeaponItem(selected) ? selected : null;

            if (_equippedGearIds.Count > 0)
            {
                var slots = new List<GearSlot>(_equippedGearIds.Keys);
                for (int i = 0; i < slots.Count; i++)
                {
                    GearSlot slot = slots[i];
                    string equippedId = _equippedGearIds[slot];
                    if (!HasGearItemById(slot, equippedId))
                    {
                        _equippedGearIds.Remove(slot);
                        if (slot == GearSlot.FaceMask)
                        {
                            EventBus.Publish(new EquipmentChangedEvent(GearSlot.FaceMask, equippedId, false));
                        }
                    }
                }
            }
        }

        private bool HasGearItemById(GearSlot gearSlot, string itemId)
        {
            if (_bag == null || gearSlot == GearSlot.None || string.IsNullOrEmpty(itemId)) return false;
            var slots = _bag.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot != null && slot.Item != null && slot.Count > 0 &&
                    slot.Item.GearSlot == gearSlot && slot.Item.Id == itemId)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Restores the selected weapon slot and worn mask from a save after the bag has been
        /// repopulated. Invalid indices or missing items resolve to safe un-equipped state.
        /// </summary>
        public void RestoreEquipmentState(InventoryBag bag, int weaponHotbarIndex, string maskItemId)
        {
            ReconcileWithInventory(bag);
            if (_bag != null && weaponHotbarIndex >= 0 && weaponHotbarIndex < _bag.TotalSlots)
            {
                ItemSO slotItem = _bag.Slots[weaponHotbarIndex].Item;
                if (IsWeaponItem(slotItem))
                {
                    SelectHotbarSlot(weaponHotbarIndex);
                }
            }

            if (IsMasked && EquippedMaskItemId != maskItemId)
            {
                ToggleMask();
            }
            if (!IsMasked && !string.IsNullOrEmpty(maskItemId))
            {
                ItemSO mask = FindGearItem(GearSlot.FaceMask);
                if (mask != null && mask.Id == maskItemId)
                {
                    ToggleMask();
                }
            }
        }

        private ItemSO GetSelectedSlotItem()
        {
            if (_bag == null || _selectedSlotIndex < 0 || _selectedSlotIndex >= _bag.Slots.Count) return null;
            var slot = _bag.Slots[_selectedSlotIndex];
            return slot != null && slot.Count > 0 ? slot.Item : null;
        }

        private ItemSO FindGearItem(GearSlot gearSlot)
        {
            if (_bag == null || gearSlot == GearSlot.None) return null;
            var slots = _bag.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot != null && slot.Item != null && slot.Count > 0 && slot.Item.GearSlot == gearSlot)
                {
                    return slot.Item;
                }
            }
            return null;
        }

        private static bool IsWeaponItem(ItemSO item)
        {
            if (item == null) return false;
            return item is WeaponSO || item.Category == ItemCategory.Weapon;
        }
    }
}
