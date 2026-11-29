using System;
using System.Collections.Generic;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Items
{
    /// <summary>
    /// Builds concrete items from templates. Everything but the 전설/신화 special lines is fixed: the item level comes
    /// from the template, main stats and regular option lines are the template's values at that level × tier × grade.
    /// </summary>
    public static class ItemGenerator
    {
        public static ItemInstance Generate(ItemTemplate template, ItemGrade grade, int itemLevel, IRandomSource random)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            if (random == null) throw new ArgumentNullException(nameof(random));

            var item = new ItemInstance
            {
                Uid = ItemUid.Next(),
                TemplateId = template.Id,
                Name = template.Name,
                SlotType = template.SlotType,
                Grade = grade,
                ItemLevel = template.Level > 0 ? template.Level : Math.Max(1, itemLevel),
            };
            ApplyTemplate(item, template);
            // Special lines (전설 1, 신화 2) from the slot group's pool, using the grade's own range — the only random part.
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

        /// <summary>Regular option lines of a grade: 노말 0 · 매직 1 · 고급 2 · 영웅+ 3, one fewer on set pieces (set bonus budget).</summary>
        public static int RegularLines(ItemTemplate template, ItemGrade grade)
        {
            int lines = ItemGrades.OptionLines(grade);
            if (!string.IsNullOrEmpty(template.SetId)) lines = Math.Max(0, lines - 1);
            return Math.Min(lines, template.OptionPool?.Length ?? 0);
        }

        /// <summary>
        /// The fixed regular lines: <see cref="RegularLines"/> stats taken from the middle of the template's pool each time
        /// (pool [a b c d e f] → d, then c, then e — the picks the balance model always assumed), each at the middle of its
        /// range plus level growth, × tier × grade. Higher grades keep the lower grades' lines and add one.
        /// Set pieces whose set restores a share of the given-up line get that next stat as one more, smaller line.
        /// </summary>
        public static List<ItemOption> FixedOptions(ItemTemplate template, ItemGrade grade, int itemLevel)
        {
            var result = new List<ItemOption>();
            float scale = template.TierMultiplier * ItemGrades.OptionMultiplier(grade);
            int lines = RegularLines(template, grade);
            var pool = new List<ItemStat>(template.OptionPool ?? Array.Empty<ItemStat>());
            float restored = ItemSets.Find(template.SetId)?.RestoredLine ?? 0f;
            int total = restored > 0f && lines < Math.Min(ItemGrades.OptionLines(grade), pool.Count) ? lines + 1 : lines;
            for (int i = 0; i < total; i++)
            {
                int pick = pool.Count / 2;
                var stat = pool[pick];
                pool.RemoveAt(pick);
                var (min, max, perLevel) = ItemStats.OptionRange(stat);
                float v = RoundOption(stat, ((min + max) * 0.5f + perLevel * (Math.Max(1, itemLevel) - 1)) * scale);
                if (i >= lines) v = RoundOption(stat, v * restored);
                result.Add(new ItemOption(stat, v));
            }
            return result;
        }

        /// <summary>
        /// (Re)derives everything that comes from the template — name, type, class, set, fixed item level, both main stats
        /// and the regular option lines — from the item's grade. Used on generation and when loading saves, so retuned
        /// templates (and items from before stats were fixed) match. Grade, enhancement and special lines are kept.
        /// </summary>
        public static void ApplyTemplate(ItemInstance item, ItemTemplate template)
        {
            if (item == null || template == null) return;
            item.Name = template.Name;
            item.SlotType = template.SlotType;
            item.RequiredClass = template.RequiredClass;
            item.SetId = template.SetId;
            if (template.Level > 0) item.ItemLevel = template.Level;
            float scale = template.TierMultiplier * ItemGrades.MainMultiplier(item.Grade);
            int lv = Math.Max(1, item.ItemLevel) - 1;
            item.MainStat = template.MainStat;
            item.MainValue = Round(template.MainStat, (template.MainBase + template.MainPerLevel * lv) * scale);
            item.SubStat = template.SubStat;
            item.SubValue = template.HasSub ? Round(template.SubStat, (template.SubBase + template.SubPerLevel * lv) * scale) : 0f;

            // Special lines always come last; keep them (as many as the grade has) and rebuild the regular lines in front.
            var old = item.Options ?? new List<ItemOption>();
            int specialCount = Math.Min(old.Count, Math.Min(ItemGrades.SpecialLines(item.Grade), ItemStats.SpecialPool(template.SlotType).Length));
            var options = FixedOptions(template, item.Grade, item.ItemLevel);
            options.AddRange(old.GetRange(old.Count - specialCount, specialCount));
            item.Options = options;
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
