using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    /// <summary>Account-wide bag (fixed capacity) plus currencies: gold and shard fragments (강화 재료).</summary>
    [Serializable]
    public sealed class Inventory
    {
        public const int DefaultCapacity = 40;

        public int Capacity = DefaultCapacity;
        public List<ItemInstance> Items = new List<ItemInstance>();
        public int Gold;
        public int Shards;
        /// <summary>균열 핵: raid material for +11 and above (source arrives with raids).</summary>
        public int RiftCores;
        /// <summary>Stackable consumables (potions). Do not use bag slots.</summary>
        public List<ConsumableStack> Consumables = new List<ConsumableStack>();

        [field: NonSerialized] public event Action Changed;

        public bool IsFull => Items.Count >= Capacity;

        public bool TryAdd(ItemInstance item)
        {
            if (item == null || IsFull) return false;
            Items.Add(item);
            Changed?.Invoke();
            return true;
        }

        public ItemInstance Find(long uid) => Items.Find(i => i.Uid == uid);

        public bool Remove(long uid)
        {
            int index = Items.FindIndex(i => i.Uid == uid);
            if (index < 0) return false;
            Items.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        public void AddCurrency(int gold, int shards, int cores = 0)
        {
            if (gold == 0 && shards == 0 && cores == 0) return;
            Gold = Math.Max(0, Gold + gold);
            Shards = Math.Max(0, Shards + shards);
            RiftCores = Math.Max(0, RiftCores + cores);
            Changed?.Invoke();
        }

        /// <summary>Removes currencies (callers check affordability first). Clamped at zero.</summary>
        public void Spend(int gold, int shards, int cores)
        {
            Gold = Math.Max(0, Gold - gold);
            Shards = Math.Max(0, Shards - shards);
            RiftCores = Math.Max(0, RiftCores - cores);
            Changed?.Invoke();
        }

        public bool Sell(long uid)
        {
            var item = Find(uid);
            if (item == null) return false;
            Items.Remove(item);
            Gold += item.SellPrice;
            Changed?.Invoke();
            return true;
        }

        public bool Dismantle(long uid)
        {
            var item = Find(uid);
            if (item == null) return false;
            Items.Remove(item);
            Shards += item.DismantleShards;
            Changed?.Invoke();
            return true;
        }

        public int CountOf(string consumableId)
        {
            var s = Consumables.Find(c => c.Id == consumableId);
            return s != null ? s.Count : 0;
        }

        /// <summary>Adds up to the stack cap; returns how many were actually added.</summary>
        public int AddConsumable(string consumableId, int count)
        {
            if (string.IsNullOrEmpty(consumableId) || count <= 0) return 0;
            var s = Consumables.Find(c => c.Id == consumableId);
            if (s == null) Consumables.Add(s = new ConsumableStack { Id = consumableId });
            int added = Math.Min(count, ConsumableStack.MaxStack - s.Count);
            s.Count += added;
            if (added > 0) Changed?.Invoke();
            return added;
        }

        public bool TryTakeConsumable(string consumableId)
        {
            var s = Consumables.Find(c => c.Id == consumableId);
            if (s == null || s.Count <= 0) return false;
            s.Count--;
            if (s.Count == 0) Consumables.Remove(s);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Pays <paramref name="gold"/> if affordable.</summary>
        public bool TrySpendGold(int gold)
        {
            if (gold < 0 || Gold < gold) return false;
            Gold -= gold;
            Changed?.Invoke();
            return true;
        }

        public void NotifyChanged() => Changed?.Invoke();
    }
}
