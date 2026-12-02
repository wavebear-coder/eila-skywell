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
        /// <summary>칼날무희 — 스킬 사용 후 4초간 일반 공격 피해 +12% (name kept from the removed combo system).</summary>
        ComboFury,
        /// <summary>별자리술사 — 6초 안에 서로 다른 스킬 3종을 쓰면 스킬 피해 +12% (name kept from the removed star system).</summary>
        StarAlignment,
        /// <summary>추적자 — 내 약점 표식이 붙은 적에게 주는 피해 +12%.</summary>
        TrapHunter,
        /// <summary>샘지기 — 아군 회복 시 회복량 60%를 주변 적 2명에게 피해 + 4초간 스킬 피해 +10%; 샘 안의 적을 스킬로 맞혀도 버프.</summary>
        Judgement,
    }

    /// <summary>
    /// GDD §7.4 raid sets. Class sets (방어구 6부위) give 2/4/6-piece bonuses, the common set (장신구 3부위) 2/3.
    /// Pieces are counted per slot type (two rings of a set count once). Bonuses scale with the lowest grade among
    /// the worn pieces (raids drop 전설 ×1.0 / 신화 ×1.2; 고급 0.8 · 영웅 0.9 for old items) unless the set is a legacy set.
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
            /// <summary>Share (0~1) of the given-up regular option line that this set's pieces keep.</summary>
            public float RestoredLine;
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

        /// <summary>Class set ids indexed by ClassId (방벽수, 칼날무희, 별자리술사, 추적자, 샘지기) — the Lv.30 raid's sets.</summary>
        public static readonly string[] ClassSets = { Bulwark, BladeDancer, Astromancer, Tracker, Wellkeeper };

        /// <summary>Raids (Lv.30, 45, 60, 75, 90). Raid 0 drops the original sets; later raids drop their own copies.</summary>
        public const int RaidCount = 5;

        /// <summary>Names of the later raids' sets: 5 class sets (ClassId order) + the accessory set.</summary>
        private static readonly string[][] RaidSetNames =
        {
            null,
            new[] { "늪지 방벽", "안개 칼춤", "흐린 별의 예언", "늪 사냥꾼", "정화의 샘", "마녀의 눈물" },
            new[] { "빙염 성채", "서리불 검무", "빙하 성좌", "설원 추적자", "빙천의 샘", "거인의 심장" },
            new[] { "고대 방패왕", "유적 검무", "고대 별의 기록", "유적 추적자", "고대 성수", "수호자의 인장" },
            new[] { "심연의 불굴", "공허 칼날춤", "심연 별무리", "공허 사냥꾼", "심연의 심판", "군주의 왕관석" },
        };

        /// <summary>Set bonus scale per raid: flat values (공격력, 방어력, 치명타 …) / percent values.</summary>
        private static readonly float[] RaidFlatScale = { 1f, 1.36f, 1.6f, 1.84f, 2.08f };
        private static readonly float[] RaidPercentScale = { 1f, 1.15f, 1.3f, 1.45f, 1.6f };

        /// <summary>
        /// Flat scale of the tiers above 2 pieces (직업 4세트), per raid and class (ClassId order), against the values written
        /// in the table below (the Lv.30 sets are scaled too). Tuned so a full set beats plain pieces by 10~15% at every
        /// raid and never shrinks from one raid to the next; 0 drops the line. Percent values use
        /// <see cref="RaidPercentScale"/> at every tier. 장신구 3세트 has percent bonuses only.
        /// </summary>
        private static readonly float[][] RaidFullFlatScale =
        {
            new[] { 0.48f, 0.72f, 0.24f, 0.08f, 0f },
            new[] { 0.56f, 0.84f, 0.28f, 0.08f, 0f },
            new[] { 0.64f, 0.96f, 0.48f, 0.08f, 0f },
            new[] { 1.68f, 0.96f, 1.16f, 0.08f, 0.12f },
            new[] { 1.68f, 0.96f, 1.16f, 0.08f, 0.12f },
        };

        /// <summary>
        /// Share of the regular option line a set piece gives up that it gets back, per raid
        /// (<see cref="SetDefinition.RestoredLine"/>).
        /// </summary>
        private static readonly float[] RaidRestoredLine = { 0.15f, 0.30f, 0.55f, 0.55f, 0f };

        /// <summary>Class set ids of raid <paramref name="raid"/> (ClassId order).</summary>
        public static string[] ClassSetsOf(int raid) =>
            raid <= 0 ? (string[])ClassSets.Clone() : Array.ConvertAll(ClassSets, id => $"{id}_r{raid + 1}");

        /// <summary>Accessory set id of raid <paramref name="raid"/> (목걸이 · 반지 · 팔찌).</summary>
        public static string AccessorySetOf(int raid) => raid <= 0 ? RiftEye : $"{RiftEye}_r{raid + 1}";

        /// <summary>Display names of raid <paramref name="raid"/>'s sets: 5 class sets + the accessory set.</summary>
        public static string[] SetNamesOf(int raid)
        {
            var ids = ClassSetsOf(raid);
            var names = new string[ids.Length + 1];
            for (int i = 0; i < ids.Length; i++) names[i] = Find(ids[i])?.Name ?? ids[i];
            names[ids.Length] = Find(AccessorySetOf(raid))?.Name ?? AccessorySetOf(raid);
            return names;
        }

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
                        T(4, SetEffect.None, O(ItemStat.DamageReductionPct, 4f), O(ItemStat.MaxHealth, 60f)),
                        T(6, SetEffect.LowHealthGuard),
                    },
                },
                new SetDefinition
                {
                    Id = BladeDancer, Name = "칼바람 춤사위", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Attack, 10f), O(ItemStat.AttackSpeedPct, 3f)),
                        T(4, SetEffect.None, O(ItemStat.CritDamagePct, 10f), O(ItemStat.Attack, 15f)),
                        T(6, SetEffect.ComboFury),
                    },
                },
                new SetDefinition
                {
                    Id = Astromancer, Name = "별무리 예언", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Attack, 10f), O(ItemStat.Crit, 50f)),
                        T(4, SetEffect.None, O(ItemStat.SkillDamagePct, 10f), O(ItemStat.Attack, 15f)),
                        T(6, SetEffect.StarAlignment),
                    },
                },
                new SetDefinition
                {
                    Id = Tracker, Name = "그림자 추격자", PieceCount = 6,
                    Tiers = new[]
                    {
                        T(2, SetEffect.None, O(ItemStat.Attack, 15f), O(ItemStat.Accuracy, 30f)),
                        T(4, SetEffect.None, O(ItemStat.BasicAttackDamagePct, 9f), O(ItemStat.Attack, 15f)),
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
                        T(3, SetEffect.None, O(ItemStat.SkillDamagePct, 4f), O(ItemStat.BasicAttackDamagePct, 4f)),
                    },
                },
            };
            var dict = new Dictionary<string, SetDefinition>();
            foreach (var s in list) dict[s.Id] = s;

            // Every class set: 2세트 방어력 / 4세트 방어력 + 공격력 base values on top of its own bonuses (raid gear ≈ 영웅~전설
            // field gear). The 4세트 values are then scaled per raid and class (RaidFullFlatScale; 0 removes the line).
            foreach (var id in ClassSets)
            {
                var tiers = dict[id].Tiers;
                tiers[0].Bonuses = Merge(tiers[0].Bonuses, O(ItemStat.Defense, ClassSetDefense));
                tiers[1].Bonuses = Merge(tiers[1].Bonuses, O(ItemStat.Defense, ClassSetDefense), O(ItemStat.Attack, ClassSetAttack));
            }

            // Later raids: same pieces and effects, new names, bigger numbers.
            for (int raid = 1; raid < RaidCount; raid++)
            {
                var names = RaidSetNames[raid];
                var sources = new string[ClassSets.Length + 1];
                ClassSets.CopyTo(sources, 0);
                sources[ClassSets.Length] = RiftEye;
                for (int i = 0; i < sources.Length; i++)
                {
                    var src = dict[sources[i]];
                    string id = i < ClassSets.Length ? $"{src.Id}_r{raid + 1}" : $"{RiftEye}_r{raid + 1}";
                    var tiers = new Tier[src.Tiers.Length];
                    for (int t = 0; t < tiers.Length; t++)
                    {
                        float flat = src.Tiers[t].Pieces > 2 && i < ClassSets.Length ? RaidFullFlatScale[raid][i] : RaidFlatScale[raid];
                        // 샘지기 2세트: 45 · 60만 낮춤 (75 · 90은 풀세트 +10% 유지를 위해 상한 +8% 초과를 허용).
                        if (src.Id == Wellkeeper && src.Tiers[t].Pieces == 2 && raid <= 2) flat *= 0.85f;
                        tiers[t] = T(src.Tiers[t].Pieces, src.Tiers[t].Effect,
                            ScaleBonuses(src.Tiers[t].Bonuses, flat, RaidPercentScale[raid]));
                    }
                    dict[id] = new SetDefinition { Id = id, Name = names[i], PieceCount = src.PieceCount, Tiers = tiers };
                }
            }

            // The Lv.30 4-piece scale goes last: the later raids are derived from the unscaled values.
            for (int c = 0; c < ClassSets.Length; c++)
                foreach (var tier in dict[ClassSets[c]].Tiers)
                    if (tier.Pieces > 2) tier.Bonuses = ScaleBonuses(tier.Bonuses, RaidFullFlatScale[0][c], RaidPercentScale[0]);

            for (int raid = 0; raid < RaidCount; raid++)
            {
                foreach (var id in ClassSetsOf(raid)) dict[id].RestoredLine = RaidRestoredLine[raid];
                dict[AccessorySetOf(raid)].RestoredLine = RaidRestoredLine[raid];
            }
            return dict;
        }

        /// <summary>Flat / percent values times their scale, one decimal; lines scaled to 0 are left out.</summary>
        private static ItemOption[] ScaleBonuses(ItemOption[] source, float flat, float percent)
        {
            var result = new List<ItemOption>();
            foreach (var o in source)
            {
                float value = (float)Math.Round(o.Value * (ItemStats.IsPercent(o.Stat) ? percent : flat), 1);
                if (value > 0f) result.Add(O(o.Stat, value));
            }
            return result.ToArray();
        }

        /// <summary>
        /// Base 방어력 every class set adds at 2 and at 4 pieces, and 공격력 at 4 pieces (item Lv.8 values). The 4세트 part is
        /// then scaled by <see cref="RaidFullFlatScale"/>, so it is not what a set ends up with (샘지기 30~60: none).
        /// </summary>
        public const float ClassSetDefense = 12f, ClassSetAttack = 10f;

        /// <summary>Adds <paramref name="extra"/> to <paramref name="bonuses"/>, summing into an existing line of the same stat.</summary>
        private static ItemOption[] Merge(ItemOption[] bonuses, params ItemOption[] extra)
        {
            var result = new List<ItemOption>(bonuses);
            foreach (var e in extra)
            {
                int i = result.FindIndex(o => o.Stat == e.Stat);
                if (i >= 0) result[i] = O(e.Stat, result[i].Value + e.Value);
                else result.Add(e);
            }
            return result.ToArray();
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

        /// <summary>Set bonus multiplier for a grade: option multiplier relative to 전설, the lowest raid grade (전설 1.0, 신화 1.2).</summary>
        public static float GradeScale(ItemGrade grade) =>
            (float)Math.Round(ItemGrades.OptionMultiplier(grade) / ItemGrades.OptionMultiplier(ItemGrade.Legendary), 3); // 1.8/1.5 → exactly 1.2

        /// <summary>The multiplier a worn set currently gets (1 for legacy sets).</summary>
        public static float ScaleFor(SetDefinition set, ItemInstance[] worn) =>
            set == null || !set.ScalesWithGrade ? 1f : GradeScale(LowestGrade(worn, set.Id));

        /// <summary>
        /// 공격 / 방어 / 최대 HP set bonuses are written for item Lv.8 and grow like item main stats (base 8 + 2/level):
        /// ×(20 + Lv) / 28 — Lv.30 ≈ ×1.8. Ratings (치명·명중 …) and % bonuses don't scale with level.
        /// </summary>
        public const int FlatReferenceLevel = 8;

        public static bool ScalesWithLevel(ItemStat stat) =>
            stat == ItemStat.Attack || stat == ItemStat.Defense || stat == ItemStat.MaxHealth;

        public static float LevelScale(int itemLevel) => (20f + Math.Max(1, itemLevel)) / (20f + FlatReferenceLevel);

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
