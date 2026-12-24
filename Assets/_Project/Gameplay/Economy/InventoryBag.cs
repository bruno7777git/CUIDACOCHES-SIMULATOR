using System;
using System.Collections.Generic;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Economy;

namespace Cuidacoches.Gameplay.Economy
{
    public sealed class InventorySlot
    {
        public ItemSO Item;
        public int Count;
    }

    public sealed class InventoryBag
    {
        private readonly List<InventorySlot> _slots;

        public int TotalSlots { get; private set; }
        public IReadOnlyList<InventorySlot> Slots => _slots;

        /// <summary>Agranda la mochila en el lugar para que HUD y paneles conserven la misma referencia.</summary>
        public void ExpandTo(int minSlots)
        {
            int target = Math.Max(TotalSlots, minSlots);
            if (target < 1) target = 1;
            while (_slots.Count < target) _slots.Add(new InventorySlot());
            TotalSlots = target;
        }

        public int OccupiedSlots
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i].Item != null && _slots[i].Count > 0) count++;
                }
                return count;
            }
        }

        public InventoryBag(int slotCount = 6)
        {
            TotalSlots = Math.Max(1, slotCount);
            _slots = new List<InventorySlot>(TotalSlots);
            for (int i = 0; i < TotalSlots; i++) _slots.Add(new InventorySlot());
        }

        public bool CanAdd(ItemSO item, int quantity = 1)
        {
            if (item == null || quantity <= 0) return false;
            int remaining = quantity;
            for (int i = 0; i < _slots.Count && remaining > 0; i++)
            {
                var s = _slots[i];
                if (s.Item == item && s.Count < item.MaxStack)
                {
                    remaining -= (item.MaxStack - s.Count);
                }
                else if (s.Item == null)
                {
                    remaining -= item.MaxStack;
                }
            }
            return remaining <= 0;
        }

        public bool TryAdd(ItemSO item, int quantity = 1)
        {
            if (!CanAdd(item, quantity)) return false;
            int remaining = quantity;

            for (int i = 0; i < _slots.Count && remaining > 0; i++)
            {
                var s = _slots[i];
                if (s.Item == item && s.Count < item.MaxStack)
                {
                    int add = Math.Min(remaining, item.MaxStack - s.Count);
                    s.Count += add;
                    remaining -= add;
                }
            }

            for (int i = 0; i < _slots.Count && remaining > 0; i++)
            {
                var s = _slots[i];
                if (s.Item == null)
                {
                    int add = Math.Min(remaining, item.MaxStack);
                    s.Item = item;
                    s.Count = add;
                    remaining -= add;
                }
            }

            EventBus.Publish(new InventoryChangedEvent(OccupiedSlots, TotalSlots));
            return true;
        }

        public ItemSO ConsumeAtSlot(int index)
        {
            if (index < 0 || index >= _slots.Count) return null;
            var s = _slots[index];
            if (s.Item == null || s.Count <= 0) return null;

            var item = s.Item;
            s.Count--;
            if (s.Count <= 0) s.Item = null;
            EventBus.Publish(new InventoryChangedEvent(OccupiedSlots, TotalSlots));
            return item;
        }

        public int RemoveAtSlot(int slotIndex, int quantity)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Count || quantity <= 0) return 0;
            var s = _slots[slotIndex];
            if (s.Item == null || s.Count <= 0) return 0;

            int removed = Math.Min(quantity, s.Count);
            s.Count -= removed;
            if (s.Count <= 0)
            {
                s.Item = null;
                s.Count = 0;
            }
            EventBus.Publish(new InventoryChangedEvent(OccupiedSlots, TotalSlots));
            return removed;
        }

        public bool MoveOrSwapSlots(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= _slots.Count || toIndex < 0 || toIndex >= _slots.Count) return false;
            if (fromIndex == toIndex) return false;
            var from = _slots[fromIndex];
            if (from.Item == null || from.Count <= 0) return false;
            var to = _slots[toIndex];

            if (to.Item == null || to.Count <= 0)
            {
                to.Item = from.Item;
                to.Count = from.Count;
                from.Item = null;
                from.Count = 0;
            }
            else if (to.Item == from.Item && to.Count < from.Item.MaxStack)
            {
                int capacity = from.Item.MaxStack - to.Count;
                int moved = Math.Min(capacity, from.Count);
                to.Count += moved;
                from.Count -= moved;
                if (from.Count <= 0)
                {
                    from.Item = null;
                    from.Count = 0;
                }
            }
            else
            {
                var tmpItem = to.Item;
                int tmpCount = to.Count;
                to.Item = from.Item;
                to.Count = from.Count;
                from.Item = tmpItem;
                from.Count = tmpCount;
            }

            EventBus.Publish(new InventoryChangedEvent(OccupiedSlots, TotalSlots));
            return true;
        }

        public int FindItemSlot(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return -1;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Item != null && _slots[i].Count > 0 && _slots[i].Item.Id == itemId) return i;
            }
            return -1;
        }

        public int GetCount(string itemId)
        {
            int total = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Item != null && _slots[i].Item.Id == itemId) total += _slots[i].Count;
            }
            return total;
        }

        public int CountIllegalItems()
        {
            int total = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Item != null && _slots[i].Item.IsIllegal) total += _slots[i].Count;
            }
            return total;
        }

        public int RemoveAllIllegalItems()
        {
            int removed = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Item != null && _slots[i].Item.IsIllegal)
                {
                    removed += _slots[i].Count;
                    _slots[i].Item = null;
                    _slots[i].Count = 0;
                }
            }
            if (removed > 0) EventBus.Publish(new InventoryChangedEvent(OccupiedSlots, TotalSlots));
            return removed;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].Item = null;
                _slots[i].Count = 0;
            }
            EventBus.Publish(new InventoryChangedEvent(0, TotalSlots));
        }
    }
}
