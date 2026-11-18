using System;

namespace ProjectJ.Core.Items
{
    /// <summary>GDD §7 grades (original names): 바랜 → 단단한 → 빛나는 → 별빛 → 샘의.</summary>
    public enum ItemGrade
    {
        Worn = 0,
        Sturdy = 1,
        Shining = 2,
        Starlit = 3,
        Wellspring = 4,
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
    }

    /// <summary>GDD §7 equipment positions (9).</summary>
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
    }

    /// <summary>Stats an item can carry (main stat or option line). Pct values are percentages (5 = 5%).</summary>
    public enum ItemStat
    {
        Attack,
        Defense,
        MaxHealth,
        CritPct,
        AttackSpeedPct,
        MoveSpeedPct,
        Strength,
        Agility,
        Intelligence,
        Vitality,
        Spirit,
        Luck,
    }

    public static class ItemGrades
    {
        public const int Count = 5;

        /// <summary>Random option lines per grade (GDD §7: 0–4).</summary>
        public static int OptionLines(ItemGrade grade) => (int)grade;

        /// <summary>Main-stat multiplier per grade.</summary>
        public static float MainMultiplier(ItemGrade grade)
        {
            switch (grade)
            {
                case ItemGrade.Worn: return 1f;
                case ItemGrade.Sturdy: return 1.15f;
                case ItemGrade.Shining: return 1.35f;
                case ItemGrade.Starlit: return 1.6f;
                case ItemGrade.Wellspring: return 2f;
                default: throw new ArgumentOutOfRangeException(nameof(grade), grade, null);
            }
        }

        public static string DisplayName(ItemGrade grade)
        {
            switch (grade)
            {
                case ItemGrade.Worn: return "바랜";
                case ItemGrade.Sturdy: return "단단한";
                case ItemGrade.Shining: return "빛나는";
                case ItemGrade.Starlit: return "별빛";
                case ItemGrade.Wellspring: return "샘의";
                default: return grade.ToString();
            }
        }
    }

    public static class ItemStats
    {
        public const int Count = 12;

        public static bool IsPercent(ItemStat stat) =>
            stat == ItemStat.CritPct || stat == ItemStat.AttackSpeedPct || stat == ItemStat.MoveSpeedPct;

        public static string DisplayName(ItemStat stat)
        {
            switch (stat)
            {
                case ItemStat.Attack: return "공격력";
                case ItemStat.Defense: return "방어력";
                case ItemStat.MaxHealth: return "최대 HP";
                case ItemStat.CritPct: return "치명타";
                case ItemStat.AttackSpeedPct: return "공격 속도";
                case ItemStat.MoveSpeedPct: return "이동 속도";
                case ItemStat.Strength: return "힘";
                case ItemStat.Agility: return "민첩";
                case ItemStat.Intelligence: return "지능";
                case ItemStat.Vitality: return "체력";
                case ItemStat.Spirit: return "정신";
                case ItemStat.Luck: return "행운";
                default: return stat.ToString();
            }
        }

        public static string Format(ItemStat stat, float value) =>
            IsPercent(stat) ? $"{DisplayName(stat)} +{value:0.#}%" : $"{DisplayName(stat)} +{value:0}";

        /// <summary>Random option value range at item level 1, plus growth per item level.</summary>
        public static (float min, float max, float perLevel) OptionRange(ItemStat stat)
        {
            switch (stat)
            {
                case ItemStat.Attack: return (2f, 5f, 0.6f);
                case ItemStat.Defense: return (2f, 4f, 0.5f);
                case ItemStat.MaxHealth: return (10f, 25f, 5f);
                case ItemStat.CritPct: return (1f, 2.5f, 0.05f);
                case ItemStat.AttackSpeedPct: return (2f, 5f, 0.05f);
                case ItemStat.MoveSpeedPct: return (2f, 4f, 0.03f);
                default: return (1f, 3f, 0.3f); // primary stats
            }
        }

        /// <summary>Equipment positions an item of this type may occupy.</summary>
        public static bool Fits(ItemSlotType type, EquipSlot slot)
        {
            switch (type)
            {
                case ItemSlotType.Ring: return slot == EquipSlot.Ring1 || slot == EquipSlot.Ring2;
                default: return (int)type == (int)slot; // enums share order up to Necklace
            }
        }
    }
}
