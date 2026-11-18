using System;
using System.Collections.Generic;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;

namespace ProjectJ.Core.Save
{
    public enum SaveCheck
    {
        Ok,
        /// <summary>Written by a newer build; loading could lose data.</summary>
        FromNewerVersion,
    }

    /// <summary>Version migration and defensive clean-up applied to every loaded save.</summary>
    public static class SaveRules
    {
        public static SaveCheck Migrate(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Version > SaveData.CurrentVersion) return SaveCheck.FromNewerVersion;
            // v0 → v1: nothing to convert yet (first versioned format). Future steps go here, in order.
            data.Version = SaveData.CurrentVersion;
            return SaveCheck.Ok;
        }

        /// <summary>
        /// Clamps out-of-range values, drops empty/duplicate items (JsonUtility turns nulls into blank objects),
        /// and keeps <see cref="SaveData.LastItemUid"/> above every stored id.
        /// </summary>
        public static void Sanitize(SaveData data)
        {
            if (data.Bag == null) data.Bag = new Inventory();
            if (data.Classes == null) data.Classes = new List<ClassSave>();
            var bag = data.Bag;
            bag.Capacity = Math.Max(Inventory.DefaultCapacity, bag.Capacity);
            bag.Gold = Math.Max(0, bag.Gold);
            bag.Shards = Math.Max(0, bag.Shards);
            bag.RiftCores = Math.Max(0, bag.RiftCores);

            var seen = new HashSet<long>();
            long maxUid = data.LastItemUid;
            bag.Items = CleanItems(bag.Items, seen, ref maxUid);

            var classSeen = new HashSet<int>();
            data.Classes.RemoveAll(c => c == null || !classSeen.Add(c.ClassId));
            foreach (var c in data.Classes)
            {
                var p = c.Progress ?? (c.Progress = new CharacterProgress());
                p.Level = Math.Max(1, Math.Min(LevelCurve.MaxLevel, p.Level));
                p.Exp = p.Level >= LevelCurve.MaxLevel ? 0 : Math.Max(0, Math.Min(p.Exp, LevelCurve.ExpToNext(p.Level) - 1));
                p.FreePoints = Math.Max(0, p.FreePoints);

                var slots = new HashSet<int>();
                var kept = new List<EquippedItem>();
                foreach (var e in c.Equipment ?? new List<EquippedItem>())
                {
                    if (e == null || e.Slot < 0 || e.Slot >= EquipmentSet.SlotCount || !slots.Add(e.Slot)) continue;
                    if (!IsReal(e.Item) || !seen.Add(e.Item.Uid)) continue;
                    if (!ItemStats.Fits(e.Item.SlotType, (EquipSlot)e.Slot)) continue;
                    ClampItem(e.Item);
                    maxUid = Math.Max(maxUid, e.Item.Uid);
                    kept.Add(e);
                }
                c.Equipment = kept;
            }
            data.LastItemUid = maxUid;
            data.LockoutClears = Math.Max(0, data.LockoutClears);
        }

        private static List<ItemInstance> CleanItems(List<ItemInstance> items, HashSet<long> seen, ref long maxUid)
        {
            var kept = new List<ItemInstance>();
            if (items == null) return kept;
            foreach (var item in items)
            {
                if (!IsReal(item) || !seen.Add(item.Uid)) continue;
                ClampItem(item);
                maxUid = Math.Max(maxUid, item.Uid);
                kept.Add(item);
            }
            return kept;
        }

        private static bool IsReal(ItemInstance item) => item != null && !string.IsNullOrEmpty(item.TemplateId) && item.Uid > 0;

        private static void ClampItem(ItemInstance item)
        {
            item.ItemLevel = Math.Max(1, item.ItemLevel);
            item.Enhance = Math.Max(0, Math.Min(Enhancement.MaxLevel, item.Enhance));
            item.EnhanceFailures = Math.Max(0, item.EnhanceFailures);
            if (item.Options == null) item.Options = new List<ItemOption>();
            if (string.IsNullOrEmpty(item.SetId)) item.SetId = null;
        }

        public static EquipmentSet ToEquipment(ClassSave save)
        {
            var set = new EquipmentSet();
            if (save?.Equipment == null) return set;
            foreach (var e in save.Equipment) set.Slots[e.Slot] = e.Item;
            return set;
        }

        public static List<EquippedItem> FromEquipment(EquipmentSet set)
        {
            var list = new List<EquippedItem>();
            if (set == null) return list;
            for (int i = 0; i < EquipmentSet.SlotCount; i++)
                if (set.Slots[i] != null) list.Add(new EquippedItem { Slot = i, Item = set.Slots[i] });
            return list;
        }
    }
}
