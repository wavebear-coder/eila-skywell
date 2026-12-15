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
            // v0 → v1: nothing to convert (first versioned format).
            // v1 → v2: new fields (consumables, storage, learned skills) default to empty; skills already
            //          unlocked by level are granted by the game layer while SkillsGrandfathered is false.
            if (data.Version < 2) data.SkillsGrandfathered = false;
            // v2 → v3: 치명타 and 이동 속도 became ratings (was %): crit ×10 (10 = 1%), move ×5 (1 = 0.01 m/s ≈ 0.2%).
            //          Main stats are re-derived from the templates by the game layer on load anyway.
            if (data.Version < 3) ConvertPercentStats(data);
            // v3 → v4: 1차 스탯 removed (GDD §5). Stat points disappear (levels grow stats automatically); item lines with
            //          힘·민첩·지능·체력·정신·행운 become the nearest 세부 능력치 (same-stat lines merged).
            if (data.Version < 4) ConvertPrimaryOptions(data);
            // v4 → v5: 명예 (in the bag) and its award log are new and start empty.
            if (data.Version < 5 && data.Bag != null)
            {
                data.Bag.Honor = 0;
                data.Bag.HonorLog = new List<Combat.HonorAward>();
            }
            // v5 → v6: 골드 int → long. JSON 숫자는 그대로 읽히므로 변환 없음(음수는 Sanitize가 0으로).
            // v6 → v7: 순례 단련 단계와 펫 결정 판매 한도는 새 필드 — 없으면 0 / 빈 값으로 읽혀 변환 불필요(범위는 Sanitize).
            data.Version = SaveData.CurrentVersion;
            return SaveCheck.Ok;
        }

        public const float OldCritPctToRating = 10f;
        public const float OldMovePctToRating = 5f;

        private static void ConvertPercentStats(SaveData data)
        {
            void Convert(ItemInstance item)
            {
                if (item == null) return;
                item.MainValue = Scale(item.MainStat, item.MainValue);
                if (item.Options == null) return;
                for (int i = 0; i < item.Options.Count; i++)
                {
                    var o = item.Options[i];
                    item.Options[i] = new ItemOption(o.Stat, Scale(o.Stat, o.Value));
                }
            }
            foreach (var item in data.Bag?.Items ?? new List<ItemInstance>()) Convert(item);
            foreach (var item in data.Storage?.Items ?? new List<ItemInstance>()) Convert(item);
            foreach (var c in data.Classes ?? new List<ClassSave>())
                foreach (var e in c?.Equipment ?? new List<EquippedItem>()) Convert(e?.Item);
        }

        private static float Scale(ItemStat stat, float value)
        {
            if (stat == ItemStat.Crit) return (float)Math.Round(value * OldCritPctToRating);
            if (stat == ItemStat.MoveSpeed) return (float)Math.Round(value * OldMovePctToRating);
            return value;
        }

        /// <summary>Legacy 1차 스탯 line → (new stat, value per point).</summary>
        public static (ItemStat stat, float perPoint) PrimaryReplacement(ItemStat legacy)
        {
            switch (legacy)
            {
                case ItemStat.Strength: return (ItemStat.Attack, 1f);
                case ItemStat.Agility: return (ItemStat.Attack, 0.8f);
                case ItemStat.Intelligence: return (ItemStat.Attack, 1.2f);
                case ItemStat.Vitality: return (ItemStat.MaxHealth, 10f);
                case ItemStat.Spirit: return (ItemStat.HealPowerPct, 2f);
                case ItemStat.Luck: return (ItemStat.Crit, 4f);
                default: return (legacy, 1f);
            }
        }

        /// <summary>Replaces 1차 스탯 option lines on one item (merging into an existing line of the same stat).</summary>
        public static void ConvertPrimaryOptions(ItemInstance item)
        {
            if (item?.Options == null) return;
            var result = new List<ItemOption>();
            foreach (var o in item.Options)
            {
                var (stat, k) = ItemStats.IsLegacy(o.Stat) ? PrimaryReplacement(o.Stat) : (o.Stat, 1f);
                float value = ItemStats.IsLegacy(o.Stat) ? (float)Math.Round(o.Value * k, ItemStats.IsPercent(stat) ? 1 : 0) : o.Value;
                int same = result.FindIndex(x => x.Stat == stat);
                if (same >= 0) result[same] = new ItemOption(stat, result[same].Value + value);
                else result.Add(new ItemOption(stat, value));
            }
            item.Options = result;
        }

        private static void ConvertPrimaryOptions(SaveData data)
        {
            foreach (var item in data.Bag?.Items ?? new List<ItemInstance>()) ConvertPrimaryOptions(item);
            foreach (var item in data.Storage?.Items ?? new List<ItemInstance>()) ConvertPrimaryOptions(item);
            foreach (var c in data.Classes ?? new List<ClassSave>())
                foreach (var e in c?.Equipment ?? new List<EquippedItem>()) ConvertPrimaryOptions(e?.Item);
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
            bag.Capacity = Math.Min(Inventory.MaxCapacity, Math.Max(Inventory.DefaultCapacity, bag.Capacity));
            bag.Gold = Math.Max(0, bag.Gold);
            bag.Honor = Math.Max(0, bag.Honor);
            if (bag.HonorLog == null) bag.HonorLog = new List<Combat.HonorAward>();
            bag.HonorLog.RemoveAll(a => a == null || string.IsNullOrEmpty(a.OpponentId));
            bag.Shards = Math.Max(0, bag.Shards);
            bag.WeaponScrolls = Math.Max(0, bag.WeaponScrolls);
            bag.ArmorScrolls = Math.Max(0, bag.ArmorScrolls);
            bag.AccessoryScrolls = Math.Max(0, bag.AccessoryScrolls);
            bag.RiftCores = Math.Max(0, bag.RiftCores);

            var seen = new HashSet<long>();
            long maxUid = data.LastItemUid;
            bag.Items = CleanItems(bag.Items, seen, ref maxUid);
            bag.Consumables = CleanConsumables(bag.Consumables);

            if (data.Revenge == null) data.Revenge = new Combat.RevengeList();
            data.Revenge.Sanitize();

            if (data.Storage == null) data.Storage = new Storage();
            data.Storage.Capacity = Math.Min(Storage.MaxCapacity, Math.Max(Storage.DefaultCapacity, data.Storage.Capacity));
            data.Storage.Items = CleanItems(data.Storage.Items, seen, ref maxUid);

            var classSeen = new HashSet<int>();
            data.Classes.RemoveAll(c => c == null || !classSeen.Add(c.ClassId));
            foreach (var c in data.Classes)
            {
                var p = c.Progress ?? (c.Progress = new CharacterProgress());
                p.Level = Math.Max(1, Math.Min(LevelCurve.MaxLevel, p.Level));
                p.Exp = p.Level >= LevelCurve.MaxLevel ? 0 : Math.Max(0, Math.Min(p.Exp, LevelCurve.ExpToNext(p.Level) - 1));
                var learned = new List<string>();
                foreach (var id in p.LearnedSkills ?? new List<string>())
                    if (!string.IsNullOrEmpty(id) && !learned.Contains(id)) learned.Add(id);
                p.LearnedSkills = learned;
                var exempt = new List<string>();
                foreach (var id in p.LevelExempt ?? new List<string>())
                    if (learned.Contains(id) && !exempt.Contains(id)) exempt.Add(id);
                p.LevelExempt = exempt;
                p.Awakening = Math.Max(0, Math.Min(CharacterProgress.MaxAwakening, p.Awakening));
                p.Training = PilgrimTraining.Clamp(p.Training);
                data.PetSaleCount = Math.Max(0, data.PetSaleCount);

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

        /// <summary>Merges duplicate ids, drops unknown ids and empty stacks, clamps to the stack cap.</summary>
        private static List<ConsumableStack> CleanConsumables(List<ConsumableStack> stacks)
        {
            var merged = new List<ConsumableStack>();
            if (stacks == null) return merged;
            foreach (var s in stacks)
            {
                if (s == null || s.Count <= 0 || ConsumableCatalog.Find(s.Id) == null) continue;
                var into = merged.Find(m => m.Id == s.Id);
                if (into == null) merged.Add(into = new ConsumableStack { Id = s.Id });
                into.Count = Math.Min(ConsumableStack.MaxStack, into.Count + s.Count);
            }
            return merged;
        }

        private static bool IsReal(ItemInstance item) => item != null && !string.IsNullOrEmpty(item.TemplateId) && item.Uid > 0;

        private static void ClampItem(ItemInstance item)
        {
            item.ItemLevel = Math.Max(1, item.ItemLevel);
            item.Grade = ItemGrades.Clamp(item.Grade);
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
