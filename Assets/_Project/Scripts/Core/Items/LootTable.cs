using System;
using System.Collections.Generic;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Items
{
    [Serializable]
    public struct LootEntry
    {
        public string TemplateId;
        public float Weight;
    }

    /// <summary>GDD §7 weighted loot rules (per monster / region).</summary>
    [Serializable]
    public sealed class LootTable
    {
        public int ItemRolls = 1;
        /// <summary>0..1 chance per roll that an item drops.</summary>
        public float ItemChance = 0.2f;
        public List<LootEntry> Entries = new List<LootEntry>();
        /// <summary>Weight per <see cref="ItemGrade"/> (index = grade).</summary>
        public float[] GradeWeights = { 70f, 22f, 7f, 1f, 0f, 0f };
        public int GoldMin, GoldMax;
        public float ShardChance;
        public int ShardMin, ShardMax;
    }

    public sealed class LootResult
    {
        public readonly List<ItemInstance> Items = new List<ItemInstance>();
        public int Gold;
        public int Shards;
        public bool IsEmpty => Items.Count == 0 && Gold <= 0 && Shards <= 0;
    }

    public static class LootRoller
    {
        public static LootResult Roll(LootTable table, int monsterLevel, Func<string, ItemTemplate> findTemplate, IRandomSource random)
        {
            var result = new LootResult();
            if (table == null) return result;

            if (table.GoldMax > 0) result.Gold = RangeInt(table.GoldMin, table.GoldMax, random);
            if (table.ShardMax > 0 && random.NextFloat() < table.ShardChance)
                result.Shards = RangeInt(table.ShardMin, table.ShardMax, random);

            for (int i = 0; i < table.ItemRolls; i++)
            {
                if (random.NextFloat() >= table.ItemChance) continue;
                var entry = PickEntry(table.Entries, random);
                var template = entry.HasValue ? findTemplate?.Invoke(entry.Value.TemplateId) : null;
                if (template == null) continue;
                var grade = PickGrade(table.GradeWeights, random);
                result.Items.Add(ItemGenerator.Generate(template, grade, monsterLevel, random));
            }
            return result;
        }

        public static ItemGrade PickGrade(float[] weights, IRandomSource random)
        {
            int index = PickWeighted(weights, random);
            return index < 0 ? ItemGrade.Normal : (ItemGrade)Math.Min(index, ItemGrades.Count - 1);
        }

        private static LootEntry? PickEntry(List<LootEntry> entries, IRandomSource random)
        {
            if (entries == null || entries.Count == 0) return null;
            var weights = new float[entries.Count];
            for (int i = 0; i < weights.Length; i++) weights[i] = entries[i].Weight;
            int index = PickWeighted(weights, random);
            return index < 0 ? (LootEntry?)null : entries[index];
        }

        /// <summary>Index chosen proportionally to non-negative weights; -1 if all are zero.</summary>
        public static int PickWeighted(float[] weights, IRandomSource random)
        {
            if (weights == null) return -1;
            float total = 0f;
            foreach (var w in weights) total += Math.Max(0f, w);
            if (total <= 0f) return -1;
            float roll = random.NextFloat() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                float w = Math.Max(0f, weights[i]);
                if (roll < w) return i;
                roll -= w;
            }
            for (int i = weights.Length - 1; i >= 0; i--) if (weights[i] > 0f) return i; // float edge
            return -1;
        }

        private static int RangeInt(int min, int max, IRandomSource random)
        {
            if (max <= min) return Math.Max(0, min);
            return min + Math.Min(max - min, (int)(random.NextFloat() * (max - min + 1)));
        }
    }
}
