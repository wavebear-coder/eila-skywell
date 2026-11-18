using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    /// <summary>GDD §7 raid sets: bonuses at 2 and 4 worn pieces.</summary>
    public static class ItemSets
    {
        public sealed class SetDefinition
        {
            public string Id;
            public string Name;
            public ItemOption[] TwoPiece = Array.Empty<ItemOption>();
            public ItemOption[] FourPiece = Array.Empty<ItemOption>();
        }

        public const string RiftLord = "rift_lord";

        private static readonly Dictionary<string, SetDefinition> Sets = new Dictionary<string, SetDefinition>
        {
            [RiftLord] = new SetDefinition
            {
                Id = RiftLord,
                Name = "균열군주의 잔해",
                TwoPiece = new[] { new ItemOption(ItemStat.CritPct, 5f) },
                FourPiece = new[] { new ItemOption(ItemStat.AttackSpeedPct, 10f), new ItemOption(ItemStat.MaxHealth, 200f) },
            },
        };

        public static SetDefinition Find(string id) => id != null && Sets.TryGetValue(id, out var s) ? s : null;

        public static int CountWorn(ItemInstance[] worn, string setId)
        {
            int n = 0;
            if (worn == null || string.IsNullOrEmpty(setId)) return 0;
            foreach (var item in worn) if (item != null && item.SetId == setId) n++;
            return n;
        }

        /// <summary>Adds the active set bonuses for everything worn (each set counted once).</summary>
        public static void AddBonuses(ItemInstance[] worn, ref StatBonus bonus)
        {
            if (worn == null) return;
            var seen = new HashSet<string>();
            foreach (var item in worn)
            {
                if (item == null || string.IsNullOrEmpty(item.SetId) || !seen.Add(item.SetId)) continue;
                var set = Find(item.SetId);
                if (set == null) continue;
                int count = CountWorn(worn, item.SetId);
                if (count >= 2) foreach (var o in set.TwoPiece) bonus.Add(o.Stat, o.Value);
                if (count >= 4) foreach (var o in set.FourPiece) bonus.Add(o.Stat, o.Value);
            }
        }
    }
}
