using System;
using System.Collections.Generic;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Items
{
    /// <summary>Rolls concrete items from templates: main stat by grade/level, 0–4 distinct random options.</summary>
    public static class ItemGenerator
    {
        public static ItemInstance Generate(ItemTemplate template, ItemGrade grade, int itemLevel, IRandomSource random)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            if (random == null) throw new ArgumentNullException(nameof(random));
            itemLevel = Math.Max(1, itemLevel);

            var item = new ItemInstance
            {
                Uid = ItemUid.Next(),
                TemplateId = template.Id,
                Name = template.Name,
                SlotType = template.SlotType,
                Grade = grade,
                ItemLevel = itemLevel,
                MainStat = template.MainStat,
                SetId = template.SetId,
                MainValue = Round(template.MainStat,
                    (template.MainBase + template.MainPerLevel * (itemLevel - 1)) * ItemGrades.MainMultiplier(grade)),
            };

            var pool = new List<ItemStat>(template.OptionPool);
            int lines = Math.Min(ItemGrades.OptionLines(grade), pool.Count);
            for (int i = 0; i < lines; i++)
            {
                int pick = Math.Min(pool.Count - 1, (int)(random.NextFloat() * pool.Count));
                var stat = pool[pick];
                pool.RemoveAt(pick);
                item.Options.Add(new ItemOption(stat, RollOption(stat, itemLevel, random)));
            }
            return item;
        }

        public static float RollOption(ItemStat stat, int itemLevel, IRandomSource random)
        {
            var (min, max, perLevel) = ItemStats.OptionRange(stat);
            float v = min + (max - min) * random.NextFloat() + perLevel * (Math.Max(1, itemLevel) - 1);
            return Round(stat, v);
        }

        /// <summary>Whole numbers for flat stats, one decimal for percentages.</summary>
        public static float Round(ItemStat stat, float value) =>
            ItemStats.IsPercent(stat)
                ? (float)Math.Round(value, 1, MidpointRounding.AwayFromZero)
                : (float)Math.Max(1.0, Math.Round(value, MidpointRounding.AwayFromZero));
    }
}
