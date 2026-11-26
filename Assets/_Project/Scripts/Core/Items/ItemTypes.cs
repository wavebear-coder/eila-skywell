using System;

namespace ProjectJ.Core.Items
{
    /// <summary>
    /// GDD §7 grades: 노말 → 매직 → 고급 → 영웅 → 전설 → 신화. Saved as ints, so the values must stay
    /// (0–4 are the old 바랜…샘의 grades; 신화 = 5 is new).
    /// </summary>
    public enum ItemGrade
    {
        Normal = 0,
        Magic = 1,
        Rare = 2,
        Heroic = 3,
        Legendary = 4,
        Mythic = 5,
    }

    /// <summary>What kind of item a template is. Rings fit either ring slot.</summary>
    public enum ItemSlotType
    {
        Weapon,
        Offhand,
        Helmet,
        Armor,
        Gloves,
        Boots,
        Necklace,
        Ring,
        Shoulder,
        Bracelet,
        Pants,
    }

    /// <summary>GDD §7 equipment positions (12). Values are saved, so new slots are appended.</summary>
    public enum EquipSlot
    {
        Weapon,
        Offhand,
        Helmet,
        Armor,
        Gloves,
        Boots,
        Necklace,
        Ring1,
        Ring2,
        Shoulder,
        Bracelet,
        Pants,
    }

    /// <summary>
    /// Stats an item can carry (main/sub stat or option line). "…Pct" stats are percentages; 치명타·명중·회피·
    /// 치명타 저항 and their 일반공격/스킬 variants are ratings (10 = 1%, <see cref="StatRatings"/>). Values are saved as
    /// ints, so append only. The six 1차 스탯 (힘…행운) are legacy: no longer generated, converted on load.
    /// </summary>
    public enum ItemStat
    {
        Attack,
        Defense,
        MaxHealth,
        /// <summary>치명타 rating (10 = 1% crit chance).</summary>
        Crit,
        AttackSpeedPct,
        /// <summary>이동 속도 rating (1 = +0.01 m/s).</summary>
        MoveSpeed,
        // ---- legacy 1차 스탯 (removed; kept only so old saves load — converted by SaveRules v4) ----
        Strength,
        Agility,
        Intelligence,
        Vitality,
        Spirit,
        Luck,
        /// <summary>명중 rating (10 = 1%, cancels evasion).</summary>
        Accuracy,
        /// <summary>회피 rating (10 = 1% of attacks miss).</summary>
        Evasion,

        // ---- special options (영웅 이상, see ItemStats.IsSpecial) ----
        /// <summary>치명타 피해 +% (added to the crit multiplier).</summary>
        CritDamagePct,
        /// <summary>스킬 피해 +%.</summary>
        SkillDamagePct,
        /// <summary>일반 공격 피해 +%.</summary>
        BasicAttackDamagePct,
        /// <summary>재사용 대기시간 감소 % (capped).</summary>
        CooldownReductionPct,
        /// <summary>받는 피해 감소 % (capped).</summary>
        DamageReductionPct,
        /// <summary>흡혈: % of basic-attack damage healed.</summary>
        LifestealPct,
        /// <summary>HP 재생: % of max HP per 5 seconds.</summary>
        HpRegenPct,
        /// <summary>MP 재생: % of max MP per 5 seconds.</summary>
        MpRegen,

        // ---- 세부 능력치 (GDD §5.2). Ratings: 10 = 1%. "…Pct": percent. ----
        BasicAttackPower,
        SkillAttackPower,
        DamagePct,
        StatusTargetDamagePct,
        BossDamagePct,
        /// <summary>관통: flat defense ignored.</summary>
        Penetration,
        BasicArmorIgnorePct,
        SkillArmorIgnorePct,
        BasicAccuracy,
        SkillAccuracy,
        HitRatePct,
        BasicHitRatePct,
        SkillHitRatePct,
        BasicCrit,
        SkillCrit,
        CritRatePct,
        BasicCritRatePct,
        SkillCritRatePct,
        /// <summary>극대화: damage roll forced to its maximum and +20%.</summary>
        MaximizePct,
        CastSpeedPct,
        StatusHitPct,
        BasicDefense,
        SkillDefense,
        BasicDamageReductionPct,
        SkillDamageReductionPct,
        BasicEvasion,
        SkillEvasion,
        EvasionRatePct,
        BasicEvasionRatePct,
        SkillEvasionRatePct,
        CritResist,
        BasicCritResist,
        SkillCritResist,
        CritDamageReductionPct,
        StatusResistPct,
        StatusDurationReductionPct,
        MaxHealthPct,
        HealingReceivedPct,
        PotionHealPct,
        MaxMana,
        ManaCostReductionPct,
        MoveSpeedPct,
        HealPowerPct,
        ExpGainPct,
        GoldGainPct,
        DropRatePct,

        // ---- 코스튬 옵션 (flat unless "…Pct") ----
        /// <summary>일반공격 방어력 무시: flat defense ignored by basic attacks (관통 for basic attacks only).</summary>
        BasicPenetration,
        /// <summary>스킬 방어력 무시: flat defense ignored by skills.</summary>
        SkillPenetration,
        /// <summary>공격력 증가율 % (multiplies 공격력).</summary>
        AttackPct,
        /// <summary>일반공격력 증가율 %: basic hits use (공격력 + 일반공격력) × (1 + this).</summary>
        BasicAttackPowerPct,
        /// <summary>스킬공격력 증가율 %: skill hits use (공격력 + 스킬공격력) × (1 + this).</summary>
        SkillAttackPowerPct,
        /// <summary>방어력 증가율 % (multiplies 방어력).</summary>
        DefensePct,
        /// <summary>일반공격 방어력 증가율 %: vs basic hits, (방어력 + 일반공격 방어력) × (1 + this).</summary>
        BasicDefensePct,
        /// <summary>스킬 방어력 증가율 %: vs skills, (방어력 + 스킬 방어력) × (1 + this).</summary>
        SkillDefensePct,
        /// <summary>HP 물약 회복량: flat HP added to every HP potion (before 물약 회복량 %).</summary>
        PotionHealFlat,
        /// <summary>HP 자연 회복량: flat HP every <see cref="StatFormula"/> natural-regen pulse (15 s).</summary>
        HpRegenFlat,
        /// <summary>MP 자연 회복량: flat MP added to the natural MP pulse (15 s).</summary>
        MpRegenFlat,
        /// <summary>일반공격력 무시: the attacker's attack power on basic hits against you is lowered by this (before defense).</summary>
        BasicAttackIgnore,
        /// <summary>스킬공격력 무시: the attacker's attack power on skill hits against you is lowered by this.</summary>
        SkillAttackIgnore,
        /// <summary>방어력 무시율 %: both basic and skill hits ignore this share of the target's defense (펫 특화).</summary>
        ArmorIgnorePct,
        /// <summary>공격력 무시율 %: attackers' attack power on every hit against you is lowered by this share (펫 특화).</summary>
        AttackIgnorePct,
        /// <summary>PvP 공격력 %: more damage dealt to players only (applied in combat; 펫 특화).</summary>
        PvpAttackPct,
        /// <summary>PvP 방어력 %: less damage taken from players only (applied in combat; 펫 특화).</summary>
        PvpDefensePct,
    }

    /// <summary>Stat window tabs (GDD §5.2): 공격 / 방어 / 보조. Legacy = removed 1차 스탯.</summary>
    public enum StatCategory
    {
        Attack,
        Defense,
        Utility,
        Legacy,
    }

    /// <summary>Rating → effect conversion for the number-valued stats (one place to rebalance).</summary>
    public static class StatRatings
    {
        public const float CritPerPercent = 10f;
        public const float AccuracyPerPercent = 10f;
        public const float EvasionPerPercent = 10f;
        /// <summary>회복력: 10 = 회복량 +1% (stored internally as the 회복량 증가 % / heal multiplier).</summary>
        public const float HealPowerPerPercent = 10f;
        /// <summary>Metres per second per point of 이동 속도.</summary>
        public const float MoveSpeedPerPoint = 0.01f;

        public static float CritChance(float rating) => rating / CritPerPercent / 100f;
        public static float Accuracy(float rating) => rating / AccuracyPerPercent / 100f;
        public static float Evasion(float rating) => rating / EvasionPerPercent / 100f;
        public static float MoveSpeed(float rating) => rating * MoveSpeedPerPoint;
        /// <summary>회복력 rating of a heal multiplier: ×1.00 = 0, ×4.53 = 3,530.</summary>
        public static float HealPowerRating(float multiplier) => (multiplier - 1f) * 100f * HealPowerPerPercent;
        /// <summary>회복력 rating of a 회복량 증가 % option value (4% → 40).</summary>
        public static float HealPowerRatingOfPct(float pct) => pct * HealPowerPerPercent;

        /// <summary>Any probability rating (치명타 저항, 일반공격/스킬 명중·치명타·회피 …): 10 = 1%.</summary>
        public static float Fraction(float rating) => rating / 10f / 100f;
    }

    public static class ItemGrades
    {
        public const int Count = 6;

        /// <summary>Regular option lines: 노말 0, 매직 1, 고급 2, 영웅 이상 3 (capped by the template's pool).</summary>
        public static int OptionLines(ItemGrade grade) => Math.Min(3, (int)Clamp(grade));

        /// <summary>Special option lines: 전설 1, 신화 2 (below 전설 none).</summary>
        public static int SpecialLines(ItemGrade grade) => Math.Max(0, (int)Clamp(grade) - 3);

        /// <summary>Option value multiplier per grade (regular and special).</summary>
        public static float OptionMultiplier(ItemGrade grade)
        {
            switch (Clamp(grade))
            {
                case ItemGrade.Normal: return 1f;
                case ItemGrade.Magic: return 1.1f;
                case ItemGrade.Rare: return 1.2f;
                case ItemGrade.Heroic: return 1.35f;
                case ItemGrade.Legendary: return 1.5f;
                default: return 1.8f;
            }
        }

        /// <summary>Main-stat multiplier per grade.</summary>
        public static float MainMultiplier(ItemGrade grade)
        {
            switch (Clamp(grade))
            {
                case ItemGrade.Normal: return 1f;
                case ItemGrade.Magic: return 1.15f;
                case ItemGrade.Rare: return 1.35f;
                case ItemGrade.Heroic: return 1.6f;
                case ItemGrade.Legendary: return 2f;
                default: return 2.5f; // 신화
            }
        }

        public static string DisplayName(ItemGrade grade)
        {
            switch (Clamp(grade))
            {
                case ItemGrade.Normal: return "노말";
                case ItemGrade.Magic: return "매직";
                case ItemGrade.Rare: return "고급";
                case ItemGrade.Heroic: return "영웅";
                case ItemGrade.Legendary: return "전설";
                default: return "신화";
            }
        }

        /// <summary>Out-of-range values (corrupt saves) fall back to the nearest real grade.</summary>
        public static ItemGrade Clamp(ItemGrade grade) => (ItemGrade)Math.Max(0, Math.Min(Count - 1, (int)grade));
    }

    public static class ItemStats
    {
        public const int Count = (int)ItemStat.PvpDefensePct + 1;

        /// <summary>HP/MP 재생 values are "% per this many seconds".</summary>
        public const float RegenPeriodSeconds = 5f;

        /// <summary>Caps (as fractions).</summary>
        public const float MaxCooldownReduction = 0.5f, MaxDamageReduction = 0.3f, MaxArmorIgnore = 0.5f, MaxAttackIgnore = 0.3f,
            MaxStatusDurationReduction = 0.5f, MaxManaCostReduction = 0.5f;

        public static bool IsLegacy(ItemStat stat) => stat >= ItemStat.Strength && stat <= ItemStat.Luck;

        private static bool[] _percent;

        /// <summary>Percent-valued stats: every "…Pct" stat plus MP 재생.</summary>
        public static bool IsPercent(ItemStat stat)
        {
            if (_percent == null)
            {
                var table = new bool[Count];
                for (int i = 0; i < Count; i++) table[i] = ((ItemStat)i).ToString().EndsWith("Pct") || (ItemStat)i == ItemStat.MpRegen;
                _percent = table;
            }
            int index = (int)stat;
            return index >= 0 && index < _percent.Length && _percent[index];
        }

        private static readonly ItemStat[] WeaponSpecials =
        {
            ItemStat.CritDamagePct, ItemStat.SkillDamagePct, ItemStat.BasicAttackDamagePct, ItemStat.LifestealPct, ItemStat.HpRegenPct,
            ItemStat.MpRegen, ItemStat.DamagePct, ItemStat.StatusTargetDamagePct, ItemStat.BasicArmorIgnorePct, ItemStat.SkillArmorIgnorePct,
            ItemStat.MaximizePct, ItemStat.StatusHitPct, ItemStat.CritRatePct, ItemStat.BasicCritRatePct, ItemStat.SkillCritRatePct,
            ItemStat.HitRatePct, ItemStat.BasicHitRatePct, ItemStat.SkillHitRatePct,
        };

        private static readonly ItemStat[] ArmorSpecials =
        {
            ItemStat.CritDamagePct, ItemStat.SkillDamagePct, ItemStat.BasicAttackDamagePct, ItemStat.DamageReductionPct, ItemStat.HpRegenPct,
            ItemStat.MpRegen, ItemStat.BasicDamageReductionPct, ItemStat.SkillDamageReductionPct, ItemStat.EvasionRatePct,
            ItemStat.BasicEvasionRatePct, ItemStat.SkillEvasionRatePct, ItemStat.CritDamageReductionPct,
        };

        private static readonly ItemStat[] AccessorySpecials =
        {
            ItemStat.CritDamagePct, ItemStat.SkillDamagePct, ItemStat.BasicAttackDamagePct, ItemStat.CooldownReductionPct,
            ItemStat.DamageReductionPct, ItemStat.HpRegenPct, ItemStat.MpRegen, ItemStat.DamagePct, ItemStat.MaximizePct,
            ItemStat.StatusHitPct, ItemStat.CritRatePct, ItemStat.HitRatePct, ItemStat.EvasionRatePct,
        };

        /// <summary>Special options (전설 이상): rolled from the group's special pool, shown separately.</summary>
        public static bool IsSpecial(ItemStat stat) =>
            Array.IndexOf(WeaponSpecials, stat) >= 0 || Array.IndexOf(ArmorSpecials, stat) >= 0 || Array.IndexOf(AccessorySpecials, stat) >= 0;

        /// <summary>
        /// Special option pool by item group. Exclusions (GDD §7.3): 무기·보조 — no 받는 피해 감소 / 재사용 대기시간 감소;
        /// 방어구 — no 흡혈 / 재사용 대기시간 감소; 장신구 — no 흡혈.
        /// </summary>
        public static ItemStat[] SpecialPool(ItemSlotType type) =>
            (ItemStat[])(IsWeaponGroup(type) ? WeaponSpecials : IsAccessory(type) ? AccessorySpecials : ArmorSpecials).Clone();

        public static bool IsWeaponGroup(ItemSlotType t) => t == ItemSlotType.Weapon || t == ItemSlotType.Offhand;

        public static bool IsAccessory(ItemSlotType t) => t == ItemSlotType.Necklace || t == ItemSlotType.Ring || t == ItemSlotType.Bracelet;

        public static bool IsArmorGroup(ItemSlotType t) => !IsWeaponGroup(t) && !IsAccessory(t);

        /// <summary>Stat window tab. HP-related and 받는 회복량 / 물약 회복량 are 보조.</summary>
        public static StatCategory CategoryOf(ItemStat stat)
        {
            if (IsLegacy(stat)) return StatCategory.Legacy;
            switch (stat)
            {
                case ItemStat.Defense:
                case ItemStat.BasicDefense:
                case ItemStat.SkillDefense:
                case ItemStat.DamageReductionPct:
                case ItemStat.BasicDamageReductionPct:
                case ItemStat.SkillDamageReductionPct:
                case ItemStat.Evasion:
                case ItemStat.BasicEvasion:
                case ItemStat.SkillEvasion:
                case ItemStat.EvasionRatePct:
                case ItemStat.BasicEvasionRatePct:
                case ItemStat.SkillEvasionRatePct:
                case ItemStat.CritResist:
                case ItemStat.BasicCritResist:
                case ItemStat.SkillCritResist:
                case ItemStat.CritDamageReductionPct:
                case ItemStat.StatusResistPct:
                case ItemStat.StatusDurationReductionPct:
                case ItemStat.DefensePct:
                case ItemStat.BasicDefensePct:
                case ItemStat.SkillDefensePct:
                case ItemStat.BasicAttackIgnore:
                case ItemStat.SkillAttackIgnore:
                case ItemStat.AttackIgnorePct:
                case ItemStat.PvpDefensePct:
                    return StatCategory.Defense;
                case ItemStat.MaxHealth:
                case ItemStat.MaxHealthPct:
                case ItemStat.HpRegenPct:
                case ItemStat.HealingReceivedPct:
                case ItemStat.PotionHealPct:
                case ItemStat.MaxMana:
                case ItemStat.MpRegen:
                case ItemStat.ManaCostReductionPct:
                case ItemStat.CooldownReductionPct:
                case ItemStat.MoveSpeed:
                case ItemStat.MoveSpeedPct:
                case ItemStat.HealPowerPct:
                case ItemStat.LifestealPct:
                case ItemStat.ExpGainPct:
                case ItemStat.GoldGainPct:
                case ItemStat.DropRatePct:
                case ItemStat.PotionHealFlat:
                case ItemStat.HpRegenFlat:
                case ItemStat.MpRegenFlat:
                    return StatCategory.Utility;
                default:
                    return StatCategory.Attack;
            }
        }

        public static string DisplayName(ItemStat stat)
        {
            switch (stat)
            {
                case ItemStat.Attack: return "공격력";
                case ItemStat.Defense: return "방어력";
                case ItemStat.MaxHealth: return "최대 HP";
                case ItemStat.Crit: return "치명타";
                case ItemStat.AttackSpeedPct: return "공격 속도";
                case ItemStat.MoveSpeed: return "이동 속도";
                case ItemStat.Accuracy: return "명중";
                case ItemStat.Evasion: return "회피";
                case ItemStat.CritDamagePct: return "치명타 피해";
                case ItemStat.SkillDamagePct: return "스킬 피해";
                case ItemStat.BasicAttackDamagePct: return "일반 공격 피해";
                case ItemStat.CooldownReductionPct: return "재사용 대기시간 감소";
                case ItemStat.DamageReductionPct: return "받는 피해 감소";
                case ItemStat.LifestealPct: return "흡혈";
                case ItemStat.HpRegenPct: return "HP 재생";
                case ItemStat.MpRegen: return "MP 재생";
                case ItemStat.BasicAttackPower: return "일반공격력";
                case ItemStat.SkillAttackPower: return "스킬공격력";
                case ItemStat.DamagePct: return "피해량 증가";
                case ItemStat.StatusTargetDamagePct: return "상태이상 대상 피해 증가";
                case ItemStat.BossDamagePct: return "보스 피해 증가";
                case ItemStat.Penetration: return "관통";
                case ItemStat.BasicArmorIgnorePct: return "일반공격 방어력 무시율";
                case ItemStat.SkillArmorIgnorePct: return "스킬 방어력 무시율";
                case ItemStat.BasicAccuracy: return "일반공격 명중";
                case ItemStat.SkillAccuracy: return "스킬 명중";
                case ItemStat.HitRatePct: return "명중률";
                case ItemStat.BasicHitRatePct: return "일반공격 명중률";
                case ItemStat.SkillHitRatePct: return "스킬 명중률";
                case ItemStat.BasicCrit: return "일반공격 치명타";
                case ItemStat.SkillCrit: return "스킬 치명타";
                case ItemStat.CritRatePct: return "치명타 확률";
                case ItemStat.BasicCritRatePct: return "일반공격 치명타 확률";
                case ItemStat.SkillCritRatePct: return "스킬 치명타 확률";
                case ItemStat.MaximizePct: return "극대화 확률";
                case ItemStat.CastSpeedPct: return "스킬 시전 속도";
                case ItemStat.StatusHitPct: return "상태이상 적중률";
                case ItemStat.BasicDefense: return "일반공격 방어력";
                case ItemStat.SkillDefense: return "스킬 방어력";
                case ItemStat.BasicDamageReductionPct: return "일반공격 받는 피해 감소";
                case ItemStat.SkillDamageReductionPct: return "스킬 받는 피해 감소";
                case ItemStat.BasicEvasion: return "일반공격 회피";
                case ItemStat.SkillEvasion: return "스킬 회피";
                case ItemStat.EvasionRatePct: return "회피율";
                case ItemStat.BasicEvasionRatePct: return "일반공격 회피율";
                case ItemStat.SkillEvasionRatePct: return "스킬 회피율";
                case ItemStat.CritResist: return "치명타 저항";
                case ItemStat.BasicCritResist: return "일반공격 치명타 저항";
                case ItemStat.SkillCritResist: return "스킬 치명타 저항";
                case ItemStat.CritDamageReductionPct: return "치명타 피해 감소";
                case ItemStat.StatusResistPct: return "상태이상 저항";
                case ItemStat.StatusDurationReductionPct: return "상태이상 지속시간 감소";
                case ItemStat.MaxHealthPct: return "최대 HP";
                case ItemStat.HealingReceivedPct: return "받는 회복량";
                case ItemStat.PotionHealPct: return "물약 회복량";
                case ItemStat.MaxMana: return "최대 MP";
                case ItemStat.ManaCostReductionPct: return "MP 소모 감소";
                case ItemStat.MoveSpeedPct: return "이동 속도 증가";
                case ItemStat.HealPowerPct: return "회복력";
                case ItemStat.ExpGainPct: return "경험치 획득";
                case ItemStat.GoldGainPct: return "골드 획득";
                case ItemStat.DropRatePct: return "아이템 드롭률";
                case ItemStat.BasicPenetration: return "일반공격 방어력 무시";
                case ItemStat.SkillPenetration: return "스킬 방어력 무시";
                case ItemStat.AttackPct: return "공격력 증가율";
                case ItemStat.BasicAttackPowerPct: return "일반공격력 증가율";
                case ItemStat.SkillAttackPowerPct: return "스킬공격력 증가율";
                case ItemStat.DefensePct: return "방어력 증가율";
                case ItemStat.BasicDefensePct: return "일반공격 방어력 증가율";
                case ItemStat.SkillDefensePct: return "스킬 방어력 증가율";
                case ItemStat.PotionHealFlat: return "HP 물약 회복량";
                case ItemStat.HpRegenFlat: return "HP 자연 회복량";
                case ItemStat.MpRegenFlat: return "MP 자연 회복량";
                case ItemStat.BasicAttackIgnore: return "일반공격력 무시";
                case ItemStat.SkillAttackIgnore: return "스킬공격력 무시";
                case ItemStat.ArmorIgnorePct: return "방어력 무시율";
                case ItemStat.AttackIgnorePct: return "공격력 무시율";
                case ItemStat.PvpAttackPct: return "PvP 공격력";
                case ItemStat.PvpDefensePct: return "PvP 방어력";
                case ItemStat.Strength: return "힘";
                case ItemStat.Agility: return "민첩";
                case ItemStat.Intelligence: return "지능";
                case ItemStat.Vitality: return "체력";
                case ItemStat.Spirit: return "정신";
                case ItemStat.Luck: return "행운";
                default: return stat.ToString();
            }
        }

        /// <summary>Bare value text: "5%" for percents, "50" for ratings; 회복력 shows its rating (4% → "40").</summary>
        public static string ValueText(ItemStat stat, float value) =>
            stat == ItemStat.HealPowerPct ? $"{StatRatings.HealPowerRatingOfPct(value):0.#}"
            : IsPercent(stat) ? $"{value:0.#}%" : $"{value:0.#}";

        /// <summary>Reductions read "감소 5%"; other percents "+5%"; ratings / flat "+50".</summary>
        public static string Format(ItemStat stat, float value)
        {
            switch (stat)
            {
                case ItemStat.HpRegenPct:
                case ItemStat.MpRegen: return $"{DisplayName(stat)} +{value:0.##}%/5초";
                case ItemStat.HpRegenFlat:
                case ItemStat.MpRegenFlat: return $"{DisplayName(stat)} +{value:0}/{Growth.StatFormula.NaturalRegenInterval:0}초";
                case ItemStat.LifestealPct: return $"{DisplayName(stat)} {value:0.#}% (일반 공격)";
                case ItemStat.HealPowerPct: return $"{DisplayName(stat)} +{ValueText(stat, value)}";
                case ItemStat.CooldownReductionPct:
                case ItemStat.DamageReductionPct:
                case ItemStat.BasicDamageReductionPct:
                case ItemStat.SkillDamageReductionPct:
                case ItemStat.CritDamageReductionPct:
                case ItemStat.StatusDurationReductionPct:
                case ItemStat.ManaCostReductionPct: return $"{DisplayName(stat)} {value:0.#}%";
                default: return IsPercent(stat) ? $"{DisplayName(stat)} +{value:0.#}%" : $"{DisplayName(stat)} +{value:0}";
            }
        }

        /// <summary>Random option value range at item level 1, plus growth per item level.</summary>
        public static (float min, float max, float perLevel) OptionRange(ItemStat stat)
        {
            switch (stat)
            {
                case ItemStat.Attack: return (2f, 5f, 0.6f);
                case ItemStat.Defense: return (2f, 4f, 0.5f);
                case ItemStat.MaxHealth: return (10f, 25f, 5f);
                case ItemStat.Crit: return (10f, 25f, 0.5f);
                case ItemStat.AttackSpeedPct: return (2f, 5f, 0.05f);
                case ItemStat.MoveSpeed: return (10f, 20f, 0.3f);
                case ItemStat.Accuracy: return (10f, 25f, 0.8f);
                case ItemStat.Evasion: return (8f, 18f, 0.5f);
                case ItemStat.BasicAttackPower:
                case ItemStat.SkillAttackPower: return (3f, 6f, 0.8f);
                case ItemStat.Penetration: return (2f, 4f, 0.6f);
                case ItemStat.BasicAccuracy:
                case ItemStat.SkillAccuracy: return (15f, 35f, 1f);
                case ItemStat.BasicCrit:
                case ItemStat.SkillCrit: return (15f, 35f, 0.7f);
                case ItemStat.CastSpeedPct: return (2f, 5f, 0.05f);
                case ItemStat.BasicDefense:
                case ItemStat.SkillDefense: return (3f, 6f, 0.7f);
                case ItemStat.BasicEvasion:
                case ItemStat.SkillEvasion: return (12f, 25f, 0.7f);
                case ItemStat.CritResist: return (10f, 25f, 0.6f);
                case ItemStat.BasicCritResist:
                case ItemStat.SkillCritResist: return (15f, 35f, 0.8f);
                case ItemStat.StatusResistPct:
                case ItemStat.StatusDurationReductionPct: return (3f, 6f, 0.05f);
                case ItemStat.MaxHealthPct: return (2f, 4f, 0.03f);
                case ItemStat.HealingReceivedPct:
                case ItemStat.PotionHealPct: return (3f, 6f, 0.05f);
                case ItemStat.MaxMana: return (8f, 20f, 2f);
                case ItemStat.ManaCostReductionPct: return (2f, 4f, 0.03f);
                case ItemStat.MoveSpeedPct: return (2f, 4f, 0.03f);
                case ItemStat.HealPowerPct: return (3f, 6f, 0.06f);
                case ItemStat.BossDamagePct:
                case ItemStat.ExpGainPct:
                case ItemStat.GoldGainPct:
                case ItemStat.DropRatePct: return (2f, 5f, 0f);
                default:
                    if (IsSpecial(stat))
                    {
                        var (lo, hi) = SpecialRange(stat, ItemGrade.Mythic); // reference only: specials use SpecialRange
                        return (lo, hi, 0f);
                    }
                    return (1f, 3f, 0.3f); // legacy primary stats
            }
        }

        /// <summary>
        /// Special option range for a grade (only 전설/신화 roll specials). Values are final — no level, tier or grade
        /// multiplier — and round up with ItemGenerator.RoundOption.
        /// </summary>
        public static (float min, float max) SpecialRange(ItemStat stat, ItemGrade grade)
        {
            bool mythic = ItemGrades.Clamp(grade) >= ItemGrade.Mythic;
            switch (stat)
            {
                case ItemStat.CritDamagePct:
                case ItemStat.SkillDamagePct:
                case ItemStat.BasicAttackDamagePct:
                case ItemStat.CooldownReductionPct: return mythic ? (5f, 8f) : (3f, 6f);
                case ItemStat.DamageReductionPct: return mythic ? (3.5f, 5f) : (2.5f, 4f);
                case ItemStat.LifestealPct: return mythic ? (4.5f, 7f) : (2.5f, 5f);
                case ItemStat.HpRegenPct:
                case ItemStat.MpRegen: return mythic ? (0.75f, 1f) : (0.55f, 0.8f);
                case ItemStat.DamagePct: return mythic ? (3f, 5f) : (2f, 4f);
                case ItemStat.StatusTargetDamagePct:
                case ItemStat.BasicArmorIgnorePct:
                case ItemStat.SkillArmorIgnorePct: return mythic ? (6f, 9f) : (4f, 7f);
                case ItemStat.MaximizePct: return mythic ? (5f, 8f) : (3f, 6f);
                case ItemStat.StatusHitPct: return mythic ? (8f, 13f) : (5f, 10f);
                case ItemStat.CritRatePct:
                case ItemStat.HitRatePct: return mythic ? (3f, 5f) : (2f, 4f);
                case ItemStat.BasicCritRatePct:
                case ItemStat.SkillCritRatePct:
                case ItemStat.BasicHitRatePct:
                case ItemStat.SkillHitRatePct: return mythic ? (4f, 6f) : (3f, 5f);
                case ItemStat.EvasionRatePct: return mythic ? (2.5f, 4f) : (1.5f, 3f);
                case ItemStat.BasicEvasionRatePct:
                case ItemStat.SkillEvasionRatePct: return mythic ? (3.5f, 5f) : (2.5f, 4f);
                case ItemStat.BasicDamageReductionPct:
                case ItemStat.SkillDamageReductionPct: return mythic ? (4.5f, 6.5f) : (3f, 5f);
                case ItemStat.CritDamageReductionPct: return mythic ? (8f, 13f) : (5f, 10f);
                default: return (0f, 0f);
            }
        }

        /// <summary>Equipment positions an item of this type may occupy.</summary>
        public static bool Fits(ItemSlotType type, EquipSlot slot) =>
            type == ItemSlotType.Ring ? slot == EquipSlot.Ring1 || slot == EquipSlot.Ring2 : DefaultSlot(type) == slot;

        /// <summary>The equipment position of a type (rings: Ring1).</summary>
        public static EquipSlot DefaultSlot(ItemSlotType type)
        {
            switch (type)
            {
                case ItemSlotType.Ring: return EquipSlot.Ring1;
                case ItemSlotType.Shoulder: return EquipSlot.Shoulder;
                case ItemSlotType.Bracelet: return EquipSlot.Bracelet;
                case ItemSlotType.Pants: return EquipSlot.Pants;
                default: return (EquipSlot)(int)type; // Weapon … Necklace share order
            }
        }

        /// <summary>Item type that goes into an equipment position.</summary>
        public static ItemSlotType TypeOf(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Ring1:
                case EquipSlot.Ring2: return ItemSlotType.Ring;
                case EquipSlot.Shoulder: return ItemSlotType.Shoulder;
                case EquipSlot.Bracelet: return ItemSlotType.Bracelet;
                case EquipSlot.Pants: return ItemSlotType.Pants;
                default: return (ItemSlotType)(int)slot;
            }
        }
    }
}
