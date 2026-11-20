using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    /// <summary>Conditional set effects (top tier of a class set); the game layer evaluates the condition.</summary>
    public enum SetEffect
    {
        None,
        /// <summary>방벽수 — HP 50% 이하일 때 받는 피해 감소 +8%.</summary>
        LowHealthGuard,
        /// <summary>칼날무희 — 콤보 완성 후 4초간 일반 공격 피해 +12%.</summary>
        ComboFury,
        /// <summary>별자리술사 — 별 3개 이상이 놓여 있으면 스킬 피해 +12%.</summary>
        StarAlignment,
        /// <summary>추적자 — 내 약점 표식이 붙은 적에게 주는 피해 +12%.</summary>
        TrapHunter,
        /// <summary>샘지기 — 아군 회복 시 회복량 60%를 주변 적 2명에게 피해 + 4초간 스킬 피해 +10%; 샘 안의 적을 스킬로 맞혀도 버프.</summary>
        Judgement,
    }

    /// <summary>
    /// GDD §7.4 raid sets. Class sets (방어구 6부위) give 2/4/6-piece bonuses, the common set (장신구 3부위) 2/3.
    /// Pieces are counted per slot type (two rings of a set count once). Bonuses scale with the lowest grade among
    /// the worn pieces (고급 ×1.0, 영웅 ×1.125, 전설 ×1.25, 신화 ×1.5) unless the set is a legacy set.
    /// </summary>
    public static class ItemSets
    {
        public sealed class Tier
        {
            public int Pieces;
            public ItemOption[] Bonuses = Array.Empty<ItemOption>();
            public SetEffect Effect;
        }

        public sealed class SetDefinition
        {
            public string Id;
            public string Name;
            /// <summary>Distinct slots that make up the full set.</summary>
            public int PieceCount;
            /// <summary>Legacy sets keep fixed numbers.</summary>
            public bool ScalesWithGrade = true;
            public Tier[] Tiers = Array.Empty<Tier>();
        }

        /// <summary>Legacy 4-piece raid set (no longer drops; kept for saves).</summary>
        public const string RiftLord = "rift_lord";
        public const string Bulwark = "set_bulwark";
        public const string BladeDancer = "set_bladedancer";
        public const string Astromancer = "set_astromancer";
        public const string Tracker = "set_tracker";
        public const string Wellkeeper = "set_wellkeeper";
        /// <summary>Common accessory set (목걸이·반지·팔찌).</summary>
        public const string RiftEye = "set_rift_eye";

        /// <summary>Class set ids indexed by ClassId (방벽수, 칼날무희, 별자리술사, 추적자, 샘지기).</summary>
        public static readonly string[] ClassSets = { Bulwark, BladeDancer, Astromancer, Tracker, Wellkeeper };

        private static ItemOption O(ItemStat s, float v) => new ItemOption(s, v);

        private static Tier T(int pieces, SetEffect effect, params ItemOption[] bonuses) =>
            new Tier { Pieces = pieces, Effect = effect, Bonuses = bonuses };

        private static readonly Dictionary<string, SetDefinition> Sets = Build();

        private static Dictionary<string, SetDefinition> Build()
        {
            var list = new[]
            {
                new SetDefinition
                {
                    Id = RiftLord, Name = "균열군주의 잔해", PieceCount = 4, ScalesWithGrade = false,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Crit, 50f)),
                        T(4, SetEffect.None, O(ItemStat.AttackSpeedPct, 10f), O(ItemStat.MaxHealth, 200f)),
                    },
                },
                new SetDefinition
                {
                    Id = Bulwark, Name = "불굴의 성채", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Defense, 20f), O(ItemStat.Attack, 10f)),
                        T(4, SetEffect.None, O(ItemStat.DamageReductionPct, 5f), O(ItemStat.MaxHealth, 60f)),
                        T(6, SetEffect.LowHealthGuard),
                    },
                },
                new SetDefinition
                {
                    Id = BladeDancer, Name = "칼바람 춤사위", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Attack, 10f), O(ItemStat.AttackSpeedPct, 3f)),
                        T(4, SetEffect.None, O(ItemStat.CritDamagePct, 20f), O(ItemStat.Attack, 15f)),
                        T(6, SetEffect.ComboFury),
                    },
                },
                new SetDefinition
                {
                    Id = Astromancer, Name = "별무리 예언", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Attack, 10f), O(ItemStat.Crit, 50f)),
                        T(4, SetEffect.None, O(ItemStat.SkillDamagePct, 24f), O(ItemStat.Attack, 15f)),
                        T(6, SetEffect.StarAlignment),
                    },
                },
                new SetDefinition
                {
                    Id = Tracker, Name = "그림자 추격자", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Attack, 15f), O(ItemStat.Accuracy, 30f)),
                        T(4, SetEffect.None, O(ItemStat.BasicAttackDamagePct, 18f), O(ItemStat.Attack, 15f)),
                        T(6, SetEffect.TrapHunter),
                    },
                },
                new SetDefinition
                {
                    Id = Wellkeeper, Name = "심판의 샘", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Attack, 15f), O(ItemStat.Defense, 15f)),
                        T(4, SetEffect.None, O(ItemStat.SkillDamagePct, 6f)),
                        T(6, SetEffect.Judgement),
                    },
                },
                new SetDefinition
                {
                    Id = RiftEye, Name = "균열의 눈", PieceCount = 3,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Accuracy, 60f), O(ItemStat.Attack, 10f)),
                        T(3, SetEffect.None, O(ItemStat.SkillDamagePct, 10f), O(ItemStat.BasicAttackDamagePct, 10f)),
                    },
                },
            };
            var dict = new Dictionary<string, SetDefinition>();
            foreach (var s in list) dict[s.Id] = s;
            return dict;
        }

        public static SetDefinition Find(string id) => id != null && Sets.TryGetValue(id, out var s) ? s : null;

        public static IEnumerable<SetDefinition> All => Sets.Values;

        /// <summary>Worn pieces of a set, counted once per slot type (two rings = 1).</summary>
        public static int CountWorn(ItemInstance[] worn, string setId)
        {
            if (worn == null || string.IsNullOrEmpty(setId)) return 0;
            var types = new HashSet<ItemSlotType>();
            foreach (var item in worn) if (item != null && item.SetId == setId) types.Add(item.SlotType);
            return types.Count;
        }

        /// <summary>Lowest grade among the worn pieces of a set (drives the bonus multiplier).</summary>
        public static ItemGrade LowestGrade(ItemInstance[] worn, string setId)
        {
            var lowest = ItemGrade.Mythic;
            bool any = false;
            if (worn != null)
                foreach (var item in worn)
                    if (item != null && item.SetId == setId)
                    {
                        any = true;
                        if (item.Grade < lowest) lowest = item.Grade;
                    }
            return any ? lowest : ItemGrade.Rare;
        }

        /// <summary>Set bonus multiplier for a grade: option multiplier relative to 고급 (고급 1.0 … 신화 1.5).</summary>
        public static float GradeScale(ItemGrade grade) =>
            (float)Math.Round(ItemGrades.OptionMultiplier(grade) / ItemGrades.OptionMultiplier(ItemGrade.Rare), 3); // 1.8/1.2 → exactly 1.5

        /// <summary>The multiplier a worn set currently gets (1 for legacy sets).</summary>
        public static float ScaleFor(SetDefinition set, ItemInstance[] worn) =>
            set == null || !set.ScalesWithGrade ? 1f : GradeScale(LowestGrade(worn, set.Id));

        /// <summary>
        /// 공격 / 방어 / 최대 HP set bonuses are written for item Lv.8 and grow like item main stats (base 8 + 2/level):
        /// ×(4 + Lv) / 12 — Lv.30 ≈ ×2.83. Ratings (치명·명중 …) and % bonuses don't scale with level.
        /// </summary>
        public const int FlatReferenceLevel = 8;

        public static bool ScalesWithLevel(ItemStat stat) =>
            stat == ItemStat.Attack || stat == ItemStat.Defense || stat == ItemStat.MaxHealth;

        public static float LevelScale(int itemLevel) => (4f + Math.Max(1, itemLevel)) / (4f + FlatReferenceLevel);

        /// <summary>Lowest item level among the worn pieces of <paramref name="setId"/> (reference level if none).</summary>
        public static int LowestItemLevel(ItemInstance[] worn, string setId)
        {
            int lowest = int.MaxValue;
            if (worn != null)
                foreach (var item in worn)
                    if (item != null && item.SetId == setId) lowest = Math.Min(lowest, item.ItemLevel);
            return lowest == int.MaxValue ? FlatReferenceLevel : lowest;
        }

        public static float LevelScaleFor(SetDefinition set, ItemInstance[] worn) =>
            set == null || !set.ScalesWithGrade ? 1f : LevelScale(LowestItemLevel(worn, set.Id));

        /// <summary>Bonus value after grade (and, for 공격/방어/HP, item level) scaling and option rounding.</summary>
        public static float Scaled(ItemOption bonus, float scale, float levelScale = 1f) =>
            ItemGenerator.RoundOption(bonus.Stat, bonus.Value * scale * (ScalesWithLevel(bonus.Stat) ? levelScale : 1f));

        /// <summary>Adds the active stat bonuses for everything worn (each set counted once).</summary>
        public static void AddBonuses(ItemInstance[] worn, ref StatBonus bonus)
        {
            foreach (var (set, count) in WornSets(worn))
            {
                float scale = ScaleFor(set, worn), levelScale = LevelScaleFor(set, worn);
                foreach (var tier in set.Tiers)
                    if (count >= tier.Pieces)
                        foreach (var o in tier.Bonuses) bonus.Add(o.Stat, Scaled(o, scale, levelScale));
            }
        }

        /// <summary>Active conditional effects with their grade multiplier (the game layer applies them).</summary>
        public static List<(SetEffect effect, float scale)> ActiveEffects(ItemInstance[] worn)
        {
            var result = new List<(SetEffect, float)>();
            foreach (var (set, count) in WornSets(worn))
            {
                float scale = ScaleFor(set, worn);
                foreach (var tier in set.Tiers)
                    if (count >= tier.Pieces && tier.Effect != SetEffect.None) result.Add((tier.Effect, scale));
            }
            return result;
        }

        private static IEnumerable<(SetDefinition set, int count)> WornSets(ItemInstance[] worn)
        {
            if (worn == null) yield break;
            var seen = new HashSet<string>();
            foreach (var item in worn)
            {
                if (item == null || string.IsNullOrEmpty(item.SetId) || !seen.Add(item.SetId)) continue;
                var set = Find(item.SetId);
                if (set != null) yield return (set, CountWorn(worn, item.SetId));
            }
        }
    }
}
