using System;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>GDD §7 loot rules asset (per monster/region). Probabilities are shown as configured.</summary>
    [CreateAssetMenu(menuName = "ProjectJ/Loot Table", fileName = "LootTable")]
    public sealed class LootTableData : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public ItemData Item;
            [Min(0f)] public float Weight;
        }

        [Min(0)] public int ItemRolls = 1;
        [Range(0f, 1f)] public float ItemChance = 0.2f;
        public Entry[] Entries;
        [Tooltip("Weight per grade: 노말, 매직, 고급, 영웅, 전설, 신화")]
        public float[] GradeWeights = { 70f, 22f, 7f, 1f, 0f, 0f };
        [Min(0)] public int GoldMin = 1;
        [Min(0)] public int GoldMax = 5;
        [Range(0f, 1f)] public float ShardChance = 0.3f;
        [Min(0)] public int ShardMin = 1;
        [Min(0)] public int ShardMax = 2;

        public LootTable ToTable()
        {
            var t = new LootTable
            {
                ItemRolls = ItemRolls,
                ItemChance = ItemChance,
                GradeWeights = GradeWeights,
                GoldMin = GoldMin,
                GoldMax = GoldMax,
                ShardChance = ShardChance,
                ShardMin = ShardMin,
                ShardMax = ShardMax,
            };
            if (Entries != null)
                foreach (var e in Entries)
                    if (e.Item != null) t.Entries.Add(new LootEntry { TemplateId = e.Item.Id, Weight = e.Weight });
            return t;
        }
    }
}
