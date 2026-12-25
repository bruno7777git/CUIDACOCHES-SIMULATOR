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

        public bool IsGearEquipped(GearSlot slot) => slot != GearSlot.None && _equippedGearIds.ContainsKey(slot);

        public string GetEquippedGearId(GearSlot slot) => _equippedGearIds.TryGetValue(slot, out var id) ? id : string.Empty;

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

        public bool ToggleMask() => ToggleGear(GearSlot.FaceMask);

        public bool ToggleGear(GearSlot gearSlot)
        {
            if (_bag == null || gearSlot == GearSlot.None) return false;

            if (_equippedGearIds.TryGetValue(gearSlot, out string previousId))
            {
                _equippedGearIds.Remove(gearSlot);
                EventBus.Publish(new EquipmentChangedEvent(gearSlot, previousId, false));
                return true;
            }

            ItemSO gear = FindGearItem(gearSlot);
            if (gear == null) return false;
            _equippedGearIds[gearSlot] = gear.Id;
            EventBus.Publish(new EquipmentChangedEvent(gearSlot, gear.Id, true));
            return true;
        }

        public bool EquipGearById(string itemId)
        {
            if (_bag == null || string.IsNullOrEmpty(itemId)) return false;
            var slots = _bag.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot != null && slot.Item != null && slot.Count > 0 &&
                    slot.Item.GearSlot != GearSlot.None && slot.Item.Id == itemId)
                {
                    _equippedGearIds[slot.Item.GearSlot] = itemId;
                    EventBus.Publish(new EquipmentChangedEvent(slot.Item.GearSlot, itemId, true));
                    return true;
                }
            }
            return false;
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
        /// Restores the selected weapon slot, worn mask and equipped gear from a save after the bag has been
        /// repopulated. Invalid indices or missing items resolve to safe un-equipped state.
        /// </summary>
        public void RestoreEquipmentState(
            InventoryBag bag,
            int weaponHotbarIndex,
            string maskItemId,
            IEnumerable<string> equippedGearIds = null)
        {
            ReconcileWithInventory(bag);
            if (_bag != null && weaponHotbarIndex >= 0 && weaponHotbarIndex < _bag.TotalSlots &&
                IsWeaponItem(_bag.Slots[weaponHotbarIndex].Item))
            {
                SelectHotbarSlot(weaponHotbarIndex);
            }
            else
            {
                _selectedSlotIndex = -1;
                _equippedWeapon = null;
            }

            if (IsMasked && EquippedMaskItemId != maskItemId)
            {
                ToggleMask();
            }
            if (!IsMasked && !string.IsNullOrEmpty(maskItemId))
            {
                EquipGearById(maskItemId);
            }

            if (equippedGearIds != null)
            {
                foreach (var gearId in equippedGearIds)
                {
                    if (!string.IsNullOrEmpty(gearId) && gearId != EquippedMaskItemId)
                    {
                        EquipGearById(gearId);
                    }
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
