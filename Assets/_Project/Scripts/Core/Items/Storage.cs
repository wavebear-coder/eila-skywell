using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    /// <summary>창고: account-wide item storage, separate from the bag. Items move whole (uid preserved).</summary>
    [Serializable]
    public sealed class Storage
    {
        /// <summary>처음 창고 칸 수.</summary>
        public const int DefaultCapacity = 60;
        /// <summary>창고 확장 한도 (가방과 같음). 1칸 <see cref="Inventory.ExpandCostPerSlot"/> 샘결정.</summary>
        public const int MaxCapacity = Inventory.MaxCapacity;

        public int Capacity = DefaultCapacity;
        public List<ItemInstance> Items = new List<ItemInstance>();

        public bool IsFull => Items.Count >= Capacity;

        /// <summary>How many more slots can still be bought.</summary>
        public int ExpandableSlots => Math.Max(0, MaxCapacity - Capacity);

        /// <summary>창고 확장: buys up to <paramref name="slots"/> slots with 샘결정. Returns the slots bought (0 = nothing spent).</summary>
        public int Expand(Cosmetics.CosmeticCollection wallet, int slots) =>
            Inventory.BuySlots(ref Capacity, MaxCapacity, wallet, slots);

        public ItemInstance Find(long uid) => Items.Find(i => i.Uid == uid);

        /// <summary>Bag → storage. False if the item isn't in the bag or storage is full.</summary>
        public bool Deposit(Inventory bag, long uid)
        {
            var item = bag?.Find(uid);
            if (item == null || IsFull) return false;
            bag.Remove(uid);
            Items.Add(item);
            return true;
        }

        /// <summary>Storage → bag. False if not stored here or the bag is full.</summary>
        public bool Withdraw(Inventory bag, long uid)
        {
            var item = Find(uid);
            if (item == null || bag == null || bag.IsFull) return false;
            Items.Remove(item);
            bag.TryAdd(item);
            return true;
        }
    }
}
