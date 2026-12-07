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

        public static Score Evaluate(ClassId cls, ItemInstance[] worn, int level = Level, int raid = 0)
        {
            var profile = DefaultContent.CreateClass(cls).ToProfile();
            var bonus = new StatBonus();
            foreach (var item in worn) item?.AddTo(ref bonus);
            ItemSets.AddBonuses(worn, ref bonus);
            var s = StatFormula.Derive(profile, level, bonus);

            float dmgBonus = 1f + s.DamageBonus + (s.BasicAttackDamage + s.SkillDamage) * 0.5f;
            float reduction = s.DamageReduction;
            foreach (var (effect, scale) in ItemSets.ActiveEffects(worn))
            {
                switch (effect)
                {
                    case SetEffect.LowHealthGuard: reduction += SetEffectController.LowHealthGuard * scale * ConditionalUptime; break;
                    case SetEffect.ComboFury: dmgBonus += SetEffectController.ComboFuryBonus * scale * ConditionalUptime * 0.5f; break; // basic only
                    case SetEffect.StarAlignment: dmgBonus += SetEffectController.StarAlignmentBonus * scale * ConditionalUptime * 0.5f; break; // skills only; 6 s / 3 different skills (자동 전투 가동률 약 75% 손계산, 측정 후 조정 — 현재는 기존 가정 유지)
                    case SetEffect.TrapHunter: dmgBonus += SetEffectController.TrapHunterBonus * scale * ConditionalUptime; break;
                    case SetEffect.Judgement: dmgBonus += SetEffectController.JudgementBuff * scale * ConditionalUptime * 0.5f + 0.05f * scale; break; // + burst
                }
            }
            s.DamageReduction = reduction;
            // Against the raid boss: every 세부 능력치 counts (basic and skill hits averaged).
            var boss = DefaultContent.CreateRaidBoss(raid);
            var target = boss.Stats;
            float perHit = (ExpectedHit(s, target, true) + ExpectedHit(s, target, false)) * 0.5f;
            float dps = perHit / Math.Max(0.1f, s.AttackInterval) * dmgBonus;
            var attacker = target;
            attacker.CritChance = 0f;
            float taken = (ExpectedHit(attacker, s, true) + ExpectedHit(attacker, s, false)) * 0.5f;
            float ehp = s.MaxHealth * target.Attack / Math.Max(0.01f, taken);
            UnityEngine.Object.DestroyImmediate(boss);
            return new Score(dps, ehp);
        }

        /// <summary>
        /// Expected damage of one basic (or skill) hit from <paramref name="a"/> on <paramref name="d"/> with every
        /// 세부 능력치: kind power, crit vs 치명타 저항, 방어력 (+kind) after 무시 % and 관통, damage bonuses, 극대화,
        /// 받는 피해 감소 (+kind) and the hit chance (명중 vs 회피).
        /// </summary>
        public static float ExpectedHit(CombatStats a, CombatStats d, bool basic)
        {
            float atk = Math.Max(0f, (a.Attack + (basic ? a.BasicAttackPower : a.SkillAttackPower)) * (1f + (basic ? a.BasicPowerBonus : a.SkillPowerBonus)) * (1f - d.AttackIgnore)
                                     - (basic ? d.BasicAttackIgnore : d.SkillAttackIgnore));
            float crit = Math.Max(0f, Math.Min(StatFormula.MaxCritChance, a.CritChance + (basic ? a.BasicCritChance : a.SkillCritChance)
                                                                         - d.CritResist - (basic ? d.BasicCritResist : d.SkillCritResist)));
            float critMult = Math.Max(1f, a.CritMultiplier - d.CritDamageReduction);
            float ignore = Math.Min(ItemStats.MaxArmorIgnore, basic ? a.BasicArmorIgnore : a.SkillArmorIgnore);
            float def = Math.Max(0f, (d.Defense + (basic ? d.BasicDefense : d.SkillDefense)) * (1f + (basic ? d.BasicDefenseBonus : d.SkillDefenseBonus)) * (1f - ignore)
                                     - a.Penetration - (basic ? a.BasicPenetration : a.SkillPenetration));
            float bonus = 1f + (basic ? a.BasicAttackDamage : a.SkillDamage) + a.DamageBonus;
            float maximize = 1f + a.Maximize * (DamageCalculator.VarianceMax * DamageCalculator.MaximizeBonus - 1f);
            float reduction = Math.Min(ItemStats.MaxDamageReduction, d.DamageReduction + (basic ? d.BasicDamageReduction : d.SkillDamageReduction));
            float miss = Math.Max(0f, Math.Min(HitChance.MaxMiss, d.Evasion + (basic ? d.BasicEvasion : d.SkillEvasion)
                                                                  - a.Accuracy - (basic ? a.BasicAccuracy : a.SkillAccuracy)));
            return atk * DamageCalculator.DefenseFactor(def) * (1f + crit * (critMult - 1f)) * bonus * maximize * (1f - reduction) * (1f - miss);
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
        /// A typical hunter at <paramref name="level"/>: automatic growth (GDD §5) and 고급 field gear of the
        /// level's region (item level = level, mid rolls) in all 12 slots.
        /// </summary>
        public static CombatStats FieldHunter(ClassId cls, int level) => FieldHunter(cls, level, ItemGrade.Rare, level);

        /// <summary>Hunter wearing <paramref name="grade"/> field gear of item level <paramref name="itemLevel"/> in every slot.</summary>
        public static CombatStats FieldHunter(ClassId cls, int level, ItemGrade grade, int itemLevel)
        {
            var worn = FieldLoadout(cls, level, grade, itemLevel);
            var profile = DefaultContent.CreateClass(cls).ToProfile();
            var bonus = new StatBonus();
            foreach (var item in worn.Slots) item?.AddTo(ref bonus);
            return StatFormula.Derive(profile, level, bonus);
        }

        /// <summary>
        /// The 12 field items a <paramref name="cls"/> hunter of <paramref name="level"/> wears: the level's region tier,
        /// <paramref name="grade"/>, item level <paramref name="itemLevel"/>, mid rolls (equipped into a scratch set).
        /// </summary>
        public static EquipmentSet FieldLoadout(ClassId cls, int level, ItemGrade grade, int itemLevel) =>
            FieldLoadout(cls, level, _ => grade, itemLevel);

        /// <summary>레이드 클리어 권장 장비 (입장 제한 아님): 무기 · 갑옷 전설, 나머지 영웅 (그 레벨 사냥터 장비, 전부 +8).</summary>
        public static readonly ItemSlotType[] RaidEntryLegendarySlots = { ItemSlotType.Weapon, ItemSlotType.Armor };

        public const int RaidEntryEnhance = 8;

        public static EquipmentSet RaidEntryLoadout(ClassId cls, int level) => RaidEntryLoadout(cls, level, RaidEntryEnhance);

        /// <summary>Same grades as the recommended gear at another enhancement (+8 미만 밸런스 비교용).</summary>
        public static EquipmentSet RaidEntryLoadout(ClassId cls, int level, int enhance) =>
            FieldLoadout(cls, level, slot => Array.IndexOf(RaidEntryLegendarySlots, slot) >= 0 ? ItemGrade.Legendary : ItemGrade.Heroic, level, enhance);

        /// <summary>레이드 압도 기준 장비: 무기 · 갑옷 신화, 나머지 전설 (그 레벨 사냥터 장비, 전부 +8) — 이 정도면 자동 전투로 클리어.</summary>
        public static readonly ItemSlotType[] RaidMasteryMythicSlots = { ItemSlotType.Weapon, ItemSlotType.Armor };

        public const int RaidMasteryEnhance = 8;

        public static EquipmentSet RaidMasteryLoadout(ClassId cls, int level) =>
            FieldLoadout(cls, level, slot => Array.IndexOf(RaidMasteryMythicSlots, slot) >= 0 ? ItemGrade.Mythic : ItemGrade.Legendary, level, RaidMasteryEnhance);

        /// <summary>Max-HP pattern damage left at (or above) mastery power: 압도하면 패턴을 맞아도 자동 전투로 버틴다.</summary>
        public const float MasteredHazardScale = 0.1f;

        private static readonly Dictionary<(ClassId, int, bool), float> RaidPowerCache = new Dictionary<(ClassId, int, bool), float>();

        /// <summary>CombatPower of <paramref name="cls"/> at <paramref name="level"/> in the raid-entry (false) or mastery (true) loadout.</summary>
        public static float RaidReferencePower(ClassId cls, int level, bool mastery)
        {
            var key = (cls, level, mastery);
            if (RaidPowerCache.TryGetValue(key, out var p)) return p;
            var set = mastery ? RaidMasteryLoadout(cls, level) : RaidEntryLoadout(cls, level);
            p = CombatPower(DefaultContent.CreateClass(cls).ToProfile(), level, set.Slots);
            RaidPowerCache[key] = p;
            return p;
        }

        private static readonly Dictionary<(ClassId, int, bool), float> RaidOverwhelmCache = new Dictionary<(ClassId, int, bool), float>();

        /// <summary>
        /// 압도 기준: <see cref="RaidReferencePower"/> of a character holding the 각성 its raid level allows (30 = 1차,
        /// 50 = 2차). Only 압도 uses it; the 파멸 파동 lines stay on the unawakened power.
        /// </summary>
        public static float RaidOverwhelmPower(ClassId cls, int raidLevel, bool mastery)
        {
            var key = (cls, raidLevel, mastery);
            if (RaidOverwhelmCache.TryGetValue(key, out var p)) return p;
            var set = mastery ? RaidMasteryLoadout(cls, raidLevel) : RaidEntryLoadout(cls, raidLevel);
            p = CombatPower(DefaultContent.CreateClass(cls).ToProfile(), raidLevel, set.Slots,
                CharacterProgress.AwakeningForLevel(raidLevel), cls);
            RaidOverwhelmCache[key] = p;
            return p;
        }

        /// <summary>
        /// 파멸 파동 전투력 기준 (작업장 방지), as shares of the raid-entry (+8) gear's power: below the kill line the
        /// 3페이즈 pulse kills outright, below the safe line it does so in <see cref="RaidPulseBandDeathChance"/> of the
        /// fights. Recommended grades: +0 (62~73%) always dies, +5 (80~86%) is in between. Not an entry condition.
        /// </summary>
        public const float RaidPulseKillRatio = 0.76f;
        public const float RaidPulseSafeRatio = 0.95f;
        public const float RaidPulseBandDeathChance = 0.7f;

        /// <summary>CombatPower below which the pulse of the <paramref name="raidLevel"/> raid always kills.</summary>
        public static float RaidPulseKillPower(ClassId cls, int raidLevel) => RaidReferencePower(cls, raidLevel, false) * RaidPulseKillRatio;

        /// <summary>CombatPower from which the pulse of the <paramref name="raidLevel"/> raid never kills outright.</summary>
        public static float RaidPulseSafePower(ClassId cls, int raidLevel) => RaidReferencePower(cls, raidLevel, false) * RaidPulseSafeRatio;

        /// <summary>Chance (0, <see cref="RaidPulseBandDeathChance"/> or 1) that a fight at <paramref name="power"/> ends in the pulse.</summary>
        public static float RaidPulseDeathChance(ClassId cls, int raidLevel, float power) =>
            power < RaidPulseKillPower(cls, raidLevel) ? 1f
            : power < RaidPulseSafePower(cls, raidLevel) ? RaidPulseBandDeathChance : 0f;

        /// <summary>The overload above for the gear the character wears now, at <paramref name="characterLevel"/>
        /// (a fight passes the level it started at; omitted = the current level).</summary>
        public static float RaidPulseDeathChance(PlayerProgression progression, int raidLevel, int? characterLevel = null) =>
            progression == null || progression.Class == null ? 0f
                : RaidPulseDeathChance(progression.Class.Id, raidLevel,
                    CombatPower(progression.Profile, characterLevel ?? progression.Level, progression.Equipment.Slots,
                        progression.Progress.Awakening, progression.Class.Id));

        /// <summary>
        /// 레이드 압도: pattern damage multiplier for a character of <paramref name="power"/> (CombatPower) in a raid of
        /// <paramref name="raidLevel"/>. 1 at or below the raid-entry gear's power, <see cref="MasteredHazardScale"/> at or
        /// above the mastery gear (신화 2 + 전설, +8), linear in between.
        /// </summary>
        public static float RaidHazardScale(ClassId cls, int raidLevel, float power)
        {
            float entry = RaidOverwhelmPower(cls, raidLevel, false), mastery = RaidOverwhelmPower(cls, raidLevel, true);
            float t = mastery <= entry ? 1f : Math.Max(0f, Math.Min(1f, (power - entry) / (mastery - entry)));
            return 1f + (MasteredHazardScale - 1f) * t;
        }

        public static float RaidHazardScale(PlayerProgression progression, int raidLevel) =>
            progression == null || progression.Class == null ? 1f
                : RaidHazardScale(progression.Class.Id, raidLevel, CombatPower(progression.Profile, progression.Level, progression.Equipment.Slots,
                    progression.Progress.Awakening, progression.Class.Id));

        /// <summary>Like the overload above, with a grade per slot.</summary>
        public static EquipmentSet FieldLoadout(ClassId cls, int level, Func<ItemSlotType, ItemGrade> gradeOf, int itemLevel, int enhance = 0)
        {
            var field = DefaultContent.CreateItems();
            int tier = Math.Min(DefaultContent.FieldItemTiers, HuntingGrounds.RegionOf(level) + 1); // the region's own item tier
            var rng = new MidRandom();
            var worn = new EquipmentSet();
            var bag = new Inventory { Capacity = 64 };
            void Wear(ItemData d)
            {
                if (d == null) return;
                var item = ItemGenerator.Generate(d.ToTemplate(), gradeOf(d.SlotType), Math.Max(1, itemLevel), rng);
                item.Enhance = enhance;
                bag.Items.Add(item);
                worn.Equip(bag, item.Uid, 99);
            }
            foreach (var slot in new[] { ItemSlotType.Weapon, ItemSlotType.Offhand })
                Wear(field.FirstOrDefault(d => d.Tier == tier && d.ClassExclusive && d.RequiredClass == cls && d.SlotType == slot));
            foreach (var slot in CommonSlots)
                Wear(field.FirstOrDefault(d => d.Tier == tier && !d.ClassExclusive && d.SlotType == slot));
            return worn;
        }

        /// <summary>Seconds of basic attacks to kill the same-level spot monster.</summary>
        public static float SecondsToKill(ClassId cls, int level)
        {
            var m = SpotMonster(level);
            var h = FieldHunter(cls, level);
            var target = m.Stats;
            target.Evasion += m.EffectiveEvasion;
            return m.Stats.MaxHealth / Math.Max(0.01f, ExpectedHit(h, target, true) / Math.Max(0.05f, h.AttackInterval));
        }

        /// <summary>Same-level monster hits (no crit) the hunter survives.</summary>
        public static float HitsToDie(ClassId cls, int level)
        {
            var m = SpotMonster(level);
            var h = FieldHunter(cls, level);
            var attacker = m.Stats;
            attacker.CritChance = 0f;
            return h.MaxHealth / Math.Max(1f, ExpectedHit(attacker, h, true));
        }

        /// <summary>
        /// 무리 사냥 (basic attacks only, no potions, no skills): <paramref name="pack"/> monsters of <paramref name="monsterLevel"/>
        /// engage at once; the hunter kills them one after another while every living one keeps hitting.
        /// Returns the time to clear and the share of max HP lost.
        /// </summary>
        public static (float seconds, float hpLost) PackFight(ClassId cls, int playerLevel, int monsterLevel, int pack, ItemGrade grade, int gearLag)
        {
            var m = SpotMonster(monsterLevel);
            var h = FieldHunter(cls, playerLevel, grade, playerLevel - gearLag);
            var target = m.Stats;
            target.Evasion += m.EffectiveEvasion;
            float kill = m.Stats.MaxHealth / Math.Max(0.01f, ExpectedHit(h, target, true) / Math.Max(0.05f, h.AttackInterval));
            var attacker = m.Stats;
            float dps = ExpectedHit(attacker, h, true) / Math.Max(0.05f, attacker.AttackInterval);
            float lost = dps * kill * pack * (pack + 1) * 0.5f; // pack alive, then pack−1 …
            return (kill * pack, lost / Math.Max(1f, h.MaxHealth));
        }

        /// <summary>
        /// Markdown: 4마리 판정 기준 (measured by the PlayMode test PackSurvivalSimTests) and a reference table of the
        /// harsher hand calculation (매직 field gear 2 levels behind, basic attacks only).
        /// </summary>
        public static string PackReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("## 4마리 판정 기준");
            sb.AppendLine();
            sb.AppendLine("현재 레벨 고급 장비 +3 · 자동 스킬(AUTO) · 자동 물약(HP 물약, 설정 기본값)으로 같은 레벨 4마리와 싸워 HP 손실 100% 초과(쓰러짐)가 없어야 한다. " +
                          "실전 측정: PlayMode `PackSurvivalSimTests` (Lv.1~90 전 직업, 결과 `Logs/pack-survival.csv`).");
            sb.AppendLine();
            sb.AppendLine($"## 무리 사냥 참고 계산 (판정 기준 아님: 평타만 · 물약 없음 · 매직 필드 장비 Lv−2 · 전투 밖 회복 {PlayerController.OutOfCombatRegen * 100f:0}%/초, {PlayerController.OutOfCombatRegenDelay:0}초 뒤)");
            sb.AppendLine();
            sb.AppendLine("HP 손실 = 한 무리를 다 잡을 때까지 잃는 최대 HP 비율. 회복 = 그만큼 전투 밖 회복에 걸리는 시간(대기 포함).");
            sb.AppendLine();
            sb.AppendLine("| Lv | 칼날무희 2마리 | 칼날무희 4마리 | 방벽수 2마리 | 별자리술사 2마리 | 별자리술사 4마리 | 추적자 2마리 | 샘지기 2마리 | 샘지기 4마리 | 칼날무희 2마리 회복(s) |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (int lv in new[] { 2, 5, 8, 11, 14, 17, 20, 23, 26, 29 })
            {
                string Cell(ClassId c, int pack)
                {
                    var (s, lost) = PackFight(c, lv, lv, pack, ItemGrade.Magic, 2);
                    return $"{lost * 100f:0}% · {s:0}s";
                }
                var (_, bdLost) = PackFight(ClassId.BladeDancer, lv, lv, 2, ItemGrade.Magic, 2);
                float recover = PlayerController.OutOfCombatRegenDelay + bdLost / PlayerController.OutOfCombatRegen;
                sb.AppendLine($"| {lv} | {Cell(ClassId.BladeDancer, 2)} | {Cell(ClassId.BladeDancer, 4)} | {Cell(ClassId.Bulwark, 2)} | " +
                              $"{Cell(ClassId.Astromancer, 2)} | {Cell(ClassId.Astromancer, 4)} | {Cell(ClassId.Tracker, 2)} | " +
                              $"{Cell(ClassId.Wellkeeper, 2)} | {Cell(ClassId.Wellkeeper, 4)} | {recover:0} |");
            }
            return sb.ToString();
        }

        /// <summary>Markdown: one row per level spot.</summary>
        public static string HuntingReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("## 사냥터 (레벨당 구역 1개 · 고급 필드 장비 · 기본공격 기준)");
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

        // ---------- 새 장비 비교 (HUD 장착 알림) ----------

        /// <summary>
        /// Combat power of a character wearing <paramref name="worn"/> against a same-level standard monster
        /// (√(DPS × 유효 HP), every 세부 능력치 and set bonus counted; conditional 6세트 effects ignored).
        /// </summary>
        public static float CombatPower(in ClassGrowthProfile profile, int level, ItemInstance[] worn, int awakening = 0,
            ClassId cls = default)
        {
            var bonus = new StatBonus();
            if (worn != null) foreach (var item in worn) item?.AddTo(ref bonus);
            ItemSets.AddBonuses(worn, ref bonus);
            var s = StatFormula.Derive(profile, level, bonus);
            AwakeningCatalog.ApplyStats(ref s, cls, awakening);
            var monster = new CombatStats
            {
                MaxHealth = MonsterCurve.Health(level), Attack = MonsterCurve.Attack(level), Defense = MonsterCurve.Defense(level),
                CritMultiplier = 1.5f, AttackInterval = 1f,
                Evasion = Math.Min(0.15f, Math.Max(0, level - 1) * 0.012f), // same as CharacterData.EffectiveEvasion
            };
            float dps = (ExpectedHit(s, monster, true) + ExpectedHit(s, monster, false)) * 0.5f / Math.Max(0.1f, s.AttackInterval);
            float taken = (ExpectedHit(monster, s, true) + ExpectedHit(monster, s, false)) * 0.5f;
            float ehp = s.MaxHealth * monster.Attack / Math.Max(0.01f, taken);
            return (float)Math.Sqrt(Math.Max(0f, dps) * Math.Max(0f, ehp));
        }

        /// <summary>
        /// How much stronger (fraction, 0.05 = +5%) the character gets by wearing <paramref name="item"/> in its best slot
        /// (rings: whichever ring it replaces better). ≤ 0 when it is not an upgrade or can't be worn (class / level).
        /// </summary>
        /// <summary>Smallest gain (+0.5% 전투력) that counts as "better than what is worn" (▲, 장착 알림, 자동 판매 보호).</summary>
        public const float MinUpgradeGain = 0.005f;

        /// <summary>
        /// 최적 장비 장착: keeps wearing the bag item that raises 전투력 most (≥ <see cref="MinUpgradeGain"/>) until none does.
        /// Returns how many were equipped; <paramref name="before"/>/<paramref name="after"/> are 전투력 (<see cref="PowerScore"/>).
        /// </summary>
        public static int EquipBest(PlayerProgression progression, Inventory bag, out int before, out int after)
        {
            before = after = PowerScore(progression);
            if (progression == null || bag == null || progression.Class == null) return 0;
            int classId = (int)progression.Class.Id, equipped = 0;
            var skip = new System.Collections.Generic.HashSet<long>();
            for (int guard = 0; guard < 40; guard++)
            {
                ItemInstance best = null;
                EquipSlot bestSlot = default;
                float bestGain = MinUpgradeGain;
                foreach (var item in bag.Items)
                {
                    if (skip.Contains(item.Uid)) continue;
                    float gain = UpgradeGain(progression, item, out var slot);
                    if (gain < bestGain) continue;
                    bestGain = gain;
                    best = item;
                    bestSlot = slot;
                }
                if (best == null) break;
                if (progression.Equipment.Equip(bag, best.Uid, progression.Level, bestSlot, classId) == EquipResult.Success) equipped++;
                else skip.Add(best.Uid);
            }
            after = PowerScore(progression);
            return equipped;
        }

        public static float UpgradeGain(PlayerProgression progression, ItemInstance item, out EquipSlot slot) =>
            Compare(progression, item, out slot, out _, out _);

        /// <summary>전투력 shown to players: <see cref="CombatPower"/> × 10, rounded.</summary>
        public static int PowerScore(float combatPower) => (int)Math.Round(combatPower * 10f, MidpointRounding.AwayFromZero);

        /// <summary>The character's current 전투력 (<see cref="PowerScore"/>).</summary>
        public static int PowerScore(PlayerProgression progression) =>
            progression == null || progression.Class == null ? 0
                : PowerScore(CombatPower(progression.Profile, progression.Level, progression.Equipment.Slots,
                    progression.Progress.Awakening, progression.Class.Id));

        /// <summary>
        /// Like <see cref="UpgradeGain"/> but also returns 전투력 before / after wearing <paramref name="item"/> in its best slot
        /// (<see cref="PowerScore"/> units). For items that can't be worn, after = before and the gain is 0. Rings compare
        /// against the ring slot they improve most (or, when neither improves, the one they hurt least).
        /// </summary>
        public static float Compare(PlayerProgression progression, ItemInstance item, out EquipSlot slot, out int before, out int after)
        {
            slot = default;
            before = after = PowerScore(progression);
            if (progression == null || item == null || progression.Class == null) return 0f;
            if (item.SlotType == ItemSlotType.Ring) slot = EquipSlot.Ring1;
            else slot = ItemStats.DefaultSlot(item.SlotType);
            if (!item.CanBeWornBy((int)progression.Class.Id)) return 0f;
            var current = progression.Equipment.Slots;
            foreach (var worn in current) if (worn != null && worn.Uid == item.Uid) return 0f; // already worn
            var profile = progression.Profile;
            int awakening = progression.Progress.Awakening;
            var cls = progression.Class.Id;
            float basePower = CombatPower(profile, progression.Level, current, awakening, cls);
            if (basePower <= 0f) return 0f;
            float bestPower = float.MinValue;
            var candidates = item.SlotType == ItemSlotType.Ring ? new[] { EquipSlot.Ring1, EquipSlot.Ring2 } : new[] { ItemStats.DefaultSlot(item.SlotType) };
            foreach (var candidate in candidates)
            {
                var trial = (ItemInstance[])current.Clone();
                trial[(int)candidate] = item;
                float p = CombatPower(profile, progression.Level, trial, awakening, cls);
                if (p > bestPower)
                {
                    bestPower = p;
                    slot = candidate;
                }
            }
            after = PowerScore(bestPower);
            return Math.Max(0f, bestPower / basePower - 1f);
        }

        /// <summary>Markdown section for docs/BALANCE.md.</summary>
        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine($"## 세트 밸런스 (Lv{Level}, 레이드 구간 ×{DefaultContent.RaidTierMultiplier}, 중간값 옵션, 조건부 효과 가동률 {ConditionalUptime * 100f:0}%)");
            sb.AppendLine();
            sb.AppendLine("레이드는 전설·신화만 드랍 → 전설 기준. 목표: 전설 풀세트 = 단품 +10~15%(직업 세트 공격·방어 보너스 포함) · 2세트만 = 단품 +3~8% · 신화 단품 > 전설 풀세트(필수)");
            sb.AppendLine($"이 표는 Lv.{Level} 레이드만. Lv.45~90은 `ProjectJ ▸ Balance Review Data`의 C표.");
            sb.AppendLine();
            sb.AppendLine("| 직업 | 등급 | 단품 파워 | 2세트 | 풀세트(6+3) | 풀세트/단품 | 한 등급 위 단품/풀세트 |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var cls in DefaultContent.AllClasses)
            {
                foreach (var g in new[] { ItemGrade.Legendary })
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
