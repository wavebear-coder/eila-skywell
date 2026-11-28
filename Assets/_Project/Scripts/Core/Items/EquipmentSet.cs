using System;

namespace ProjectJ.Core.Items
{
    public enum EquipResult
    {
        Success,
        NotFound,
        LevelTooLow,
        InventoryFull,
        WrongSlot,
        /// <summary>Another class's exclusive weapon/offhand.</summary>
        WrongClass,
    }

    /// <summary>One character's 12 equipment positions. Equip/unequip move items to and from the shared bag.</summary>
    [Serializable]
    public sealed class EquipmentSet
    {
        public const int SlotCount = 12;

        public ItemInstance[] Slots = new ItemInstance[SlotCount];

        [field: NonSerialized] public event Action Changed;
        /// <summary>Only when something is put on; <see cref="Changed"/> also covers taking off and enhancement.</summary>
        [field: NonSerialized] public event Action Equipped;

        public ItemInstance this[EquipSlot slot] => Slots[(int)slot];

        public bool Contains(ItemInstance item) => item != null && Array.IndexOf(Slots, item) >= 0;

        /// <summary>Call after changing a worn item in place (enhancement) so stats are recomputed.</summary>
        public void NotifyChanged() => Changed?.Invoke();

        public StatBonus ComputeBonus()
        {
            var bonus = new StatBonus();
            foreach (var item in Slots) item?.AddTo(ref bonus);
            ItemSets.AddBonuses(Slots, ref bonus);
            return bonus;
        }

        /// <summary>Where an item would go: its slot, or for rings the first empty ring slot (else Ring1).</summary>
        public static EquipSlot TargetSlot(ItemSlotType type, EquipmentSet current)
        {
            if (type != ItemSlotType.Ring) return ItemStats.DefaultSlot(type);
            if (current?[EquipSlot.Ring1] == null) return EquipSlot.Ring1;
            if (current[EquipSlot.Ring2] == null) return EquipSlot.Ring2;
            return EquipSlot.Ring1;
        }

        /// <summary>Moves an item from the bag into its slot; the item it replaces goes back to the bag.</summary>
        /// <param name="classId">Wearer's class (ClassId as int) for exclusive gear; -1 skips the check.</param>
        public EquipResult Equip(Inventory bag, long uid, int characterLevel, EquipSlot? slot = null, int classId = -1)
        {
            var item = bag?.Find(uid);
            if (item == null) return EquipResult.NotFound;
            if (!item.CanBeWornBy(classId)) return EquipResult.WrongClass;
            if (characterLevel < item.RequiredLevel) return EquipResult.LevelTooLow;
            var target = slot ?? TargetSlot(item.SlotType, this);
            if (!ItemStats.Fits(item.SlotType, target)) return EquipResult.WrongSlot;

            bag.Items.Remove(item);
            var previous = Slots[(int)target];
            Slots[(int)target] = item;
            if (previous != null) bag.Items.Add(previous); // never overflows: one in, one out
            bag.NotifyChanged();
            Changed?.Invoke();
            Equipped?.Invoke();
            return EquipResult.Success;
        }

        /// <summary>
        /// Moves worn items this class may not wear (e.g. after exclusive gear was introduced) back to the bag —
        /// past its capacity if needed, so nothing is lost. Returns how many moved.
        /// </summary>
        public int ReturnForeignItems(Inventory bag, int classId)
        {
            int moved = 0;
            for (int i = 0; i < Slots.Length; i++)
            {
                var item = Slots[i];
                if (item == null || item.CanBeWornBy(classId)) continue;
                Slots[i] = null;
                bag.Items.Add(item);
                moved++;
            }
            if (moved > 0)
            {
                bag.NotifyChanged();
                Changed?.Invoke();
            }
            return moved;
        }

        public EquipResult Unequip(Inventory bag, EquipSlot slot)
        {
            var item = Slots[(int)slot];
            if (item == null) return EquipResult.NotFound;
            if (bag.IsFull) return EquipResult.InventoryFull;
            Slots[(int)slot] = null;
            bag.TryAdd(item);
            Changed?.Invoke();
            return EquipResult.Success;
        }
    }
}
