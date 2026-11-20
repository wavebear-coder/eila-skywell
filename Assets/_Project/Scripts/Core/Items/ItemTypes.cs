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
    /// Stats an item can carry (main/sub stat or option line). Only AttackSpeedPct is a percentage; 치명타·명중·회피·
    /// 이동 속도 are ratings converted by <see cref="StatRatings"/>. Values are saved as ints, so append only.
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
    }

    /// <summary>Rating → effect conversion for the number-valued stats (one place to rebalance).</summary>
    public static class StatRatings
    {
        public const float CritPerPercent = 10f;
        public const float AccuracyPerPercent = 10f;
        public const float EvasionPerPercent = 10f;
        /// <summary>Metres per second per point of 이동 속도.</summary>
        public const float MoveSpeedPerPoint = 0.01f;

        public static float CritChance(float rating) => rating / CritPerPercent / 100f;
        public static float Accuracy(float rating) => rating / AccuracyPerPercent / 100f;
        public static float Evasion(float rating) => rating / EvasionPerPercent / 100f;
        public static float MoveSpeed(float rating) => rating * MoveSpeedPerPoint;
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
        public const int Count = 22;

        /// <summary>HP/MP 재생 values are "% per this many seconds".</summary>
        public const float RegenPeriodSeconds = 5f;

        /// <summary>Caps for the capped special stats (as fractions).</summary>
        public const float MaxCooldownReduction = 0.5f, MaxDamageReduction = 0.3f;

        public static bool IsPercent(ItemStat stat) =>
            stat == ItemStat.AttackSpeedPct || IsSpecial(stat);

        /// <summary>Special options (영웅 이상): rolled from the slot's special pool, shown separately.</summary>
        public static bool IsSpecial(ItemStat stat) => stat >= ItemStat.CritDamagePct;

        /// <summary>
        /// Special option pool by item group (all 8 specials minus the group's exclusions):
        /// 무기·보조 — no 받는 피해 감소 / 재사용 대기시간 감소; 방어구 (투구·갑옷·바지·장갑·신발·어깨) — no 흡혈 / 재사용 대기시간 감소;
        /// 장신구 (목걸이·반지·팔찌) — no 흡혈.
        /// </summary>
        public static ItemStat[] SpecialPool(ItemSlotType type)
        {
            var pool = new System.Collections.Generic.List<ItemStat>();
            for (var s = ItemStat.CritDamagePct; s <= ItemStat.MpRegen; s++)
                if (!ExcludedSpecial(type, s)) pool.Add(s);
            return pool.ToArray();
        }

        public static bool IsWeaponGroup(ItemSlotType t) => t == ItemSlotType.Weapon || t == ItemSlotType.Offhand;

        public static bool IsAccessory(ItemSlotType t) => t == ItemSlotType.Necklace || t == ItemSlotType.Ring || t == ItemSlotType.Bracelet;

        public static bool IsArmorGroup(ItemSlotType t) => !IsWeaponGroup(t) && !IsAccessory(t);

        private static bool ExcludedSpecial(ItemSlotType type, ItemStat stat)
        {
            if (IsWeaponGroup(type)) return stat == ItemStat.DamageReductionPct || stat == ItemStat.CooldownReductionPct;
            if (IsAccessory(type)) return stat == ItemStat.LifestealPct;
            return stat == ItemStat.LifestealPct || stat == ItemStat.CooldownReductionPct; // 방어구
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
                case ItemStat.Strength: return "힘";
                case ItemStat.Agility: return "민첩";
                case ItemStat.Intelligence: return "지능";
                case ItemStat.Vitality: return "체력";
                case ItemStat.Spirit: return "정신";
                case ItemStat.Luck: return "행운";
                default: return stat.ToString();
            }
        }

        public static string Format(ItemStat stat, float value)
        {
            switch (stat)
            {
                case ItemStat.HpRegenPct:
                case ItemStat.MpRegen: return $"{DisplayName(stat)} +{value:0.##}%/5초";
                case ItemStat.LifestealPct: return $"{DisplayName(stat)} {value:0.#}% (일반 공격)";
                case ItemStat.CooldownReductionPct:
                case ItemStat.DamageReductionPct: return $"{DisplayName(stat)} {value:0.#}%";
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
                // Specials: rolled with SpecialRange (per grade); this returns the 신화 range for reference.
                case ItemStat.CritDamagePct:
                case ItemStat.SkillDamagePct:
                case ItemStat.BasicAttackDamagePct:
                case ItemStat.CooldownReductionPct:
                case ItemStat.DamageReductionPct:
                case ItemStat.LifestealPct:
                case ItemStat.HpRegenPct:
                case ItemStat.MpRegen:
                    var (lo, hi) = SpecialRange(stat, ItemGrade.Mythic);
                    return (lo, hi, 0f);
                default: return (1f, 3f, 0.3f); // primary stats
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
