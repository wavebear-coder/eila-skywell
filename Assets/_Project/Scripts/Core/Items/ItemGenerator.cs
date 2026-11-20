using System;
using System.Collections.Generic;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Items
{
    /// <summary>Rolls concrete items from templates: main stats by grade/level/tier, regular and special random options.</summary>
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
            };
            ApplyTemplate(item, template);

            float scale = ItemGrades.OptionMultiplier(grade);
            // Regular lines from the template pool: level growth × hunting-ground tier × grade.
            // Set pieces trade one regular line for their set bonus (GDD §7.4 power budget).
            int regular = ItemGrades.OptionLines(grade);
            if (!string.IsNullOrEmpty(template.SetId)) regular = Math.Max(0, regular - 1);
            RollLines(item, template.OptionPool, regular, itemLevel, template.TierMultiplier * scale, random);
            // Special lines (전설 1, 신화 2) from the slot group's pool, using the grade's own range.
            var specials = new List<ItemStat>(ItemStats.SpecialPool(template.SlotType));
            int specialLines = Math.Min(ItemGrades.SpecialLines(grade), specials.Count);
            for (int i = 0; i < specialLines; i++)
            {
                int pick = Math.Min(specials.Count - 1, (int)(random.NextFloat() * specials.Count));
                var stat = specials[pick];
                specials.RemoveAt(pick);
                item.Options.Add(new ItemOption(stat, RollSpecial(stat, grade, random)));
            }
            return item;
        }

        private static void RollLines(ItemInstance item, ItemStat[] source, int count, int itemLevel, float scale, IRandomSource random)
        {
            var pool = new List<ItemStat>(source ?? Array.Empty<ItemStat>());
            int lines = Math.Min(count, pool.Count);
            for (int i = 0; i < lines; i++)
            {
                int pick = Math.Min(pool.Count - 1, (int)(random.NextFloat() * pool.Count));
                var stat = pool[pick];
                pool.RemoveAt(pick);
                item.Options.Add(new ItemOption(stat, RollOption(stat, itemLevel, random, scale)));
            }
        }

        /// <summary>
        /// (Re)derives everything that comes from the template — name, type, class, set and both main stats — from
        /// the item's grade and level. Used on generation and when loading saves so retuned templates apply.
        /// Random options, grade, level and enhancement are kept.
        /// </summary>
        public static void ApplyTemplate(ItemInstance item, ItemTemplate template)
        {
            if (item == null || template == null) return;
            item.Name = template.Name;
            item.SlotType = template.SlotType;
            item.RequiredClass = template.RequiredClass;
            item.SetId = template.SetId;
            float scale = template.TierMultiplier * ItemGrades.MainMultiplier(item.Grade);
            int lv = Math.Max(1, item.ItemLevel) - 1;
            item.MainStat = template.MainStat;
            item.MainValue = Round(template.MainStat, (template.MainBase + template.MainPerLevel * lv) * scale);
            item.SubStat = template.SubStat;
            item.SubValue = template.HasSub ? Round(template.SubStat, (template.SubBase + template.SubPerLevel * lv) * scale) : 0f;
        }

        /// <summary>
        /// One option value: uniform in [min, max] (worst … best roll) plus per-level growth by item level, times
        /// <paramref name="scale"/> (tier × grade multipliers).
        /// </summary>
        public static float RollOption(ItemStat stat, int itemLevel, IRandomSource random, float scale = 1f)
        {
            var (min, max, perLevel) = ItemStats.OptionRange(stat);
            float v = (min + (max - min) * random.NextFloat() + perLevel * (Math.Max(1, itemLevel) - 1)) * scale;
            return RoundOption(stat, v);
        }

        /// <summary>Special option value: uniform in the grade's range, rounded up.</summary>
        public static float RollSpecial(ItemStat stat, ItemGrade grade, IRandomSource random)
        {
            var (min, max) = ItemStats.SpecialRange(stat, grade);
            return RoundOption(stat, min + (max - min) * random.NextFloat());
        }

        /// <summary>
        /// Option rounding: % options round UP to 0.5 steps (3.3 → 3.5), HP/MP 재생 round up to 0.05 (their whole range is
        /// below 1), flat stats to whole numbers.
        /// </summary>
        public static float RoundOption(ItemStat stat, float value)
        {
            if (stat == ItemStat.HpRegenPct || stat == ItemStat.MpRegen) return CeilTo(value, 0.05f);
            if (ItemStats.IsPercent(stat)) return CeilTo(value, 0.5f);
            return Round(stat, value);
        }

        /// <summary>Rounds up to a step, ignoring float noise (4.0000001 stays 4).</summary>
        private static float CeilTo(float value, float step)
        {
            double steps = Math.Ceiling(value / step - 1e-4);
            return (float)Math.Round(steps * step, 2);
        }

        /// <summary>Whole numbers for flat stats, one decimal for percentages.</summary>
        public static float Round(ItemStat stat, float value)
        {
            if (stat == ItemStat.HpRegenPct) return (float)Math.Round(value, 2, MidpointRounding.AwayFromZero);
            if (stat == ItemStat.MpRegen || ItemStats.IsPercent(stat)) return (float)Math.Round(value, 1, MidpointRounding.AwayFromZero);
            return (float)Math.Max(1.0, Math.Round(value, MidpointRounding.AwayFromZero));
        }
    }
}
