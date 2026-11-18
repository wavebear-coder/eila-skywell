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
        /// <summary>Raid set id (see <see cref="ItemSets"/>), or null.</summary>
        public string SetId;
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
        /// <summary>강화 단계 +0..+15.</summary>
        public int Enhance;
        /// <summary>Consecutive failed attempts at the current stage (pity counter, reset on success).</summary>
        public int EnhanceFailures;
        public ItemStat MainStat;
        public float MainValue;
        public string SetId;
        public List<ItemOption> Options = new List<ItemOption>();

        public int RequiredLevel => ItemLevel;
        public string DisplayName => Enhance > 0
            ? $"+{Enhance} {ItemGrades.DisplayName(Grade)} {Name}"
            : $"{ItemGrades.DisplayName(Grade)} {Name}";

        /// <summary>Main stat after enhancement (options are not enhanced).</summary>
        public float EffectiveMainValue => ItemGenerator.Round(MainStat, MainValue * Enhancement.MainMultiplier(Enhance));

        /// <summary>Gold received when selling.</summary>
        public int SellPrice => 4 * Math.Max(1, ItemLevel) * ((int)Grade + 1);

        /// <summary>Shard fragments received when dismantling.</summary>
        public int DismantleShards => ((int)Grade + 1) * (1 + ItemLevel / 5);

        public void AddTo(ref StatBonus bonus)
        {
            bonus.Add(MainStat, EffectiveMainValue);
            foreach (var o in Options) bonus.Add(o.Stat, o.Value);
        }
    }

    /// <summary>Monotonic item ids. The save system restores the counter via <see cref="EnsureAbove"/>.</summary>
    public static class ItemUid
    {
        private static long _last;

        public static long Next() => ++_last;

        public static long Last => _last;

        public static void EnsureAbove(long uid)
        {
            if (uid > _last) _last = uid;
        }
    }
}
