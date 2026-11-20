using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// GDD §7.4 set-balance check. Builds comparable raid-level loadouts (same item level and ×1.25 tier for every
    /// piece; deterministic mid rolls) with or without set pieces and scores them:
    /// DPS ≈ attack × crit factor ÷ interval × damage bonuses; EHP ≈ HP ÷ defense factor ÷ (1 − 피해 감소);
    /// power = √(DPS × EHP). Conditional 6세트 effects count at <see cref="ConditionalUptime"/>.
    /// </summary>
    public static class GearBalance
    {
        public const int Level = 30;
        public const float ConditionalUptime = 0.5f;

        public readonly struct Score
        {
            public readonly float Dps, Ehp;
            public Score(float dps, float ehp)
            {
                Dps = dps;
                Ehp = ehp;
            }
            public float Power => (float)Math.Sqrt(Math.Max(0f, Dps) * Math.Max(0f, Ehp));
        }

        private sealed class MidRandom : IRandomSource
        {
            public float NextFloat() => 0.5f;
        }

        private static readonly ItemSlotType[] ArmorSlots =
            { ItemSlotType.Helmet, ItemSlotType.Armor, ItemSlotType.Pants, ItemSlotType.Shoulder, ItemSlotType.Gloves, ItemSlotType.Boots };

        /// <summary>
        /// Full 12-slot loadout of one grade. <paramref name="classPieces"/> (0–6) armour slots use the class set,
        /// <paramref name="commonPieces"/> (0–3) accessories use 균열의 눈; the rest are the same templates without a set.
        /// </summary>
        public static ItemInstance[] Loadout(ClassId cls, ItemGrade grade, int classPieces, int commonPieces)
        {
            var raid = DefaultContent.CreateRaidSetItems();
            var field = DefaultContent.CreateItems();
            var rng = new MidRandom();
            var worn = new EquipmentSet();
            var bag = new Inventory { Capacity = 64 };

            ItemTemplate Prep(ItemData d, bool keepSet)
            {
                var t = d.ToTemplate();
                t.TierMultiplier = DefaultContent.RaidTierMultiplier;
                if (!keepSet) t.SetId = null;
                return t;
            }

            void Wear(ItemTemplate t)
            {
                var item = ItemGenerator.Generate(t, grade, Level, rng);
                bag.Items.Add(item);
                worn.Equip(bag, item.Uid, 99);
            }

            // Weapon + offhand: the class's 3구간 pieces (never set items), same for every comparison.
            foreach (var slot in new[] { ItemSlotType.Weapon, ItemSlotType.Offhand })
                Wear(Prep(field.First(d => d.Tier == 3 && d.ClassExclusive && d.RequiredClass == cls && d.SlotType == slot), false));

            string classSet = ItemSets.ClassSets[(int)cls];
            for (int i = 0; i < ArmorSlots.Length; i++)
                Wear(Prep(raid.First(d => d.SetId == classSet && d.SlotType == ArmorSlots[i]), i < classPieces));

            var accessories = new[] { ItemSlotType.Necklace, ItemSlotType.Ring, ItemSlotType.Bracelet };
            for (int i = 0; i < accessories.Length; i++)
                Wear(Prep(raid.First(d => d.SetId == ItemSets.RiftEye && d.SlotType == accessories[i]), i < commonPieces));
            // Second ring: never part of the set count (rings count once).
            Wear(Prep(raid.First(d => d.SetId == ItemSets.RiftEye && d.SlotType == ItemSlotType.Ring), false));
            return worn.Slots;
        }

        public static Score Evaluate(ClassId cls, ItemInstance[] worn)
        {
            var profile = DefaultContent.CreateClass(cls).ToProfile();
            var bonus = new StatBonus();
            foreach (var item in worn) item?.AddTo(ref bonus);
            ItemSets.AddBonuses(worn, ref bonus);
            var s = StatFormula.Derive(profile, Level, StatFormula.PrimaryAt(profile, Level, default), bonus);

            float dmgBonus = 1f + (s.BasicAttackDamage + s.SkillDamage) * 0.5f;
            float reduction = s.DamageReduction;
            foreach (var (effect, scale) in ItemSets.ActiveEffects(worn))
            {
                switch (effect)
                {
                    case SetEffect.LowHealthGuard: reduction += SetEffectController.LowHealthGuard * scale * ConditionalUptime; break;
                    case SetEffect.ComboFury: dmgBonus += SetEffectController.ComboFuryBonus * scale * ConditionalUptime * 0.5f; break; // basic only
                    case SetEffect.StarAlignment: dmgBonus += SetEffectController.StarAlignmentBonus * scale * ConditionalUptime * 0.5f; break; // skills only
                    case SetEffect.TrapHunter: dmgBonus += SetEffectController.TrapHunterBonus * scale * ConditionalUptime; break;
                    case SetEffect.Judgement: dmgBonus += SetEffectController.JudgementBuff * scale * ConditionalUptime * 0.5f + 0.05f * scale; break; // + burst
                }
            }
            float crit = 1f + Math.Min(StatFormula.MaxCritChance, s.CritChance) * (Math.Max(1f, s.CritMultiplier) - 1f);
            float dps = s.Attack * crit / Math.Max(0.1f, s.AttackInterval) * dmgBonus;
            float ehp = s.MaxHealth / DamageCalculator.DefenseFactor(s.Defense) / (1f - Math.Min(ItemStats.MaxDamageReduction, reduction));
            return new Score(dps, ehp);
        }

        public static Score Evaluate(ClassId cls, ItemGrade grade, int classPieces, int commonPieces) =>
            Evaluate(cls, Loadout(cls, grade, classPieces, commonPieces));

        // ---------- 사냥터 (GDD §6) ----------

        private static readonly ItemSlotType[] CommonSlots =
        {
            ItemSlotType.Helmet, ItemSlotType.Armor, ItemSlotType.Pants, ItemSlotType.Shoulder, ItemSlotType.Gloves, ItemSlotType.Boots,
            ItemSlotType.Necklace, ItemSlotType.Ring, ItemSlotType.Ring, ItemSlotType.Bracelet,
        };

        private static CharacterData[] _species;

        /// <summary>The spot monster at <paramref name="level"/> (species scaled like the runtime spawner).</summary>
        public static CharacterData SpotMonster(int level)
        {
            _species = _species ?? DefaultContent.CreateFieldSpecies();
            return HuntingGrounds.AtLevel(_species[HuntingGrounds.SpeciesIndex(level)], level);
        }

        /// <summary>
        /// A typical hunter at <paramref name="level"/>: every stat point in the class's attack stat, 고급 field gear of the
        /// level's region (item level = level, mid rolls) in all 12 slots.
        /// </summary>
        public static CombatStats FieldHunter(ClassId cls, int level)
        {
            var field = DefaultContent.CreateItems();
            int tier = HuntingGrounds.RegionOf(level) + 1;
            var rng = new MidRandom();
            var worn = new EquipmentSet();
            var bag = new Inventory { Capacity = 64 };
            void Wear(ItemData d)
            {
                if (d == null) return;
                var item = ItemGenerator.Generate(d.ToTemplate(), ItemGrade.Rare, level, rng);
                bag.Items.Add(item);
                worn.Equip(bag, item.Uid, 99);
            }
            foreach (var slot in new[] { ItemSlotType.Weapon, ItemSlotType.Offhand })
                Wear(field.FirstOrDefault(d => d.Tier == tier && d.ClassExclusive && d.RequiredClass == cls && d.SlotType == slot));
            foreach (var slot in CommonSlots)
                Wear(field.FirstOrDefault(d => d.Tier == tier && !d.ClassExclusive && d.SlotType == slot));

            var profile = DefaultContent.CreateClass(cls).ToProfile();
            float points = LevelCurve.StatPointsPerLevel * Math.Max(0, level - 1);
            var allocated = cls == ClassId.Astromancer ? new PrimaryStats(0, 0, points, 0, 0, 0)
                : cls == ClassId.Tracker ? new PrimaryStats(0, points, 0, 0, 0, 0)
                : cls == ClassId.Wellkeeper ? new PrimaryStats(0, 0, 0, 0, points, 0)
                : new PrimaryStats(points, 0, 0, 0, 0, 0);
            var bonus = new StatBonus();
            foreach (var item in worn.Slots) item?.AddTo(ref bonus);
            return StatFormula.Derive(profile, level, StatFormula.PrimaryAt(profile, level, allocated), bonus);
        }

        /// <summary>Seconds of basic attacks to kill the same-level spot monster.</summary>
        public static float SecondsToKill(ClassId cls, int level)
        {
            var m = SpotMonster(level);
            return (float)Core.Balance.BalanceMath.SecondsToKill(FieldHunter(cls, level), m.Stats.MaxHealth, m.Stats.Defense);
        }

        /// <summary>Same-level monster hits (no crit) the hunter survives.</summary>
        public static float HitsToDie(ClassId cls, int level)
        {
            var m = SpotMonster(level);
            var h = FieldHunter(cls, level);
            return h.MaxHealth / Math.Max(1f, m.Stats.Attack * DamageCalculator.DefenseFactor(h.Defense));
        }

        /// <summary>Markdown: one row per level spot.</summary>
        public static string HuntingReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("## 사냥터 (레벨당 구역 1개 · 고급 필드 장비 · 스탯 포인트 전부 공격 스탯 · 기본공격 기준)");
            sb.AppendLine();
            sb.AppendLine("| Lv | 몬스터 | HP | 공격 | 방어 | EXP | 레벨업 처치 수 | 칼날무희 처치(s) | 방벽수 처치(s) | 별자리술사 처치(s) | 칼날무희 버티는 타수 | 방벽수 버티는 타수 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            for (int lv = HuntingGrounds.MinLevel; lv <= HuntingGrounds.MaxLevel; lv++)
            {
                var m = SpotMonster(lv);
                int kills = (int)Math.Ceiling(LevelCurve.ExpToNext(lv) / (double)Math.Max(1, m.ExpReward));
                sb.AppendLine($"| {lv} | {m.DisplayName} | {m.Stats.MaxHealth:0} | {m.Stats.Attack:0.#} | {m.Stats.Defense:0.#} | {m.ExpReward:N0} | {kills} | " +
                              $"{SecondsToKill(ClassId.BladeDancer, lv):0.0} | {SecondsToKill(ClassId.Bulwark, lv):0.0} | {SecondsToKill(ClassId.Astromancer, lv):0.0} | " +
                              $"{HitsToDie(ClassId.BladeDancer, lv):0.#} | {HitsToDie(ClassId.Bulwark, lv):0.#} |");
            }
            return sb.ToString();
        }

        /// <summary>Markdown section for docs/BALANCE.md.</summary>
        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine($"## 세트 밸런스 (Lv{Level}, 레이드 구간 ×{DefaultContent.RaidTierMultiplier}, 중간값 옵션, 조건부 효과 가동률 {ConditionalUptime * 100f:0}%)");
            sb.AppendLine();
            sb.AppendLine("목표: 같은 등급 풀세트 = 단품 +5~10% · 2세트만 = 단품 ±3% · 한 등급 위 단품 > 아래 등급 풀세트");
            sb.AppendLine();
            sb.AppendLine("| 직업 | 등급 | 단품 파워 | 2세트 | 풀세트(6+3) | 풀세트/단품 | 한 등급 위 단품/풀세트 |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var cls in DefaultContent.AllClasses)
            {
                foreach (var g in new[] { ItemGrade.Rare, ItemGrade.Heroic, ItemGrade.Legendary })
                {
                    float plain = Evaluate(cls, g, 0, 0).Power;
                    float two = Evaluate(cls, g, 2, 0).Power;
                    float full = Evaluate(cls, g, 6, 3).Power;
                    float nextPlain = Evaluate(cls, g + 1, 0, 0).Power;
                    sb.AppendLine($"| {cls} | {ItemGrades.DisplayName(g)} | {plain:0} | {two / plain * 100f:0.0}% | {full:0} | " +
                                  $"{(full / plain - 1f) * 100f:+0.0;-0.0}% | {(nextPlain / full - 1f) * 100f:+0.0;-0.0}% |");
                }
            }
            return sb.ToString();
        }
    }
}
