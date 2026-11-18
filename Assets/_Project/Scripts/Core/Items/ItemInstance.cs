using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    [Serializable]
    public struct ItemOption
    {
        public ItemStat Stat;
        public float Value;

        public ItemOption(ItemStat stat, float value)
        {
            Stat = stat;
            Value = value;
        }
    }

    /// <summary>
    /// Static description of an item type, independent of grade/level. Gameplay ItemData converts to this.
    /// </summary>
    public sealed class ItemTemplate
    {
        public string Id;
        public string Name;
        public ItemSlotType SlotType;
        public ItemStat MainStat;
        public float MainBase;
        public float MainPerLevel;
        public ItemStat[] OptionPool = Array.Empty<ItemStat>();
    }

    /// <summary>
    /// One concrete item (rolled grade, level and options). Snapshot of its template's main stat so it stays
    /// valid if templates are retuned later. Serializable for the save system.
    /// </summary>
    [Serializable]
    public sealed class ItemInstance
    {
        public long Uid;
        public string TemplateId;
        public string Name;
        public ItemSlotType SlotType;
        public ItemGrade Grade;
        public int ItemLevel = 1;
        /// <summary>강화 단계 (Phase 4).</summary>
        public int Enhance;
        public ItemStat MainStat;
        public float MainValue;
        public List<ItemOption> Options = new List<ItemOption>();

        public int RequiredLevel => ItemLevel;
        public string DisplayName => $"{ItemGrades.DisplayName(Grade)} {Name}";

        /// <summary>Gold received when selling.</summary>
        public int SellPrice => 4 * Math.Max(1, ItemLevel) * ((int)Grade + 1);

        /// <summary>Shard fragments received when dismantling.</summary>
        public int DismantleShards => ((int)Grade + 1) * (1 + ItemLevel / 5);

        public void AddTo(ref StatBonus bonus)
        {
            bonus.Add(MainStat, MainValue);
            foreach (var o in Options) bonus.Add(o.Stat, o.Value);
        }
    }

    /// <summary>Monotonic item ids. The save system restores the counter via <see cref="EnsureAbove"/>.</summary>
    public static class ItemUid
    {
        private static long _last;

        public static long Next() => ++_last;

        public static void EnsureAbove(long uid)
        {
            if (uid > _last) _last = uid;
        }
    }
}
