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

        public int TotalSlots { get; }
        public IReadOnlyList<InventorySlot> Slots => _slots;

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
