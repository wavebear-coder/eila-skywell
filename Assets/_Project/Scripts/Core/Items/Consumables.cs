using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    public enum ConsumableKind
    {
        /// <summary>Restores a fixed Flat HP (× 물약 회복량).</summary>
        HealHp,
        /// <summary>Removed (MP 물약 no longer exists); kept so later values keep their numbers.</summary>
        HealMp,
        /// <summary>힘: attack +Magnitude (fraction) for Duration seconds.</summary>
        Strength,
        /// <summary>명중: accuracy +Magnitude (probability points).</summary>
        Accuracy,
        /// <summary>회피: evasion +Magnitude (probability points).</summary>
        Evasion,
        /// <summary>방어: defense +Magnitude (fraction).</summary>
        Defense,
    }

    [Serializable]
    public sealed class ConsumableStack
    {
        public const int MaxStack = 999;
        public string Id;
        public int Count;
    }

    /// <summary>One sellable consumable. Buff potions come in grades 5 (weakest, cheapest) … 1 (strongest).</summary>
    public sealed class ConsumableDef
    {
        public string Id;
        public string Name;
        public ConsumableKind Kind;
        /// <summary>1..5 for buff potions (1 = best); 0 for the HP potion.</summary>
        public int Grade;
        public float Magnitude;
        public float Flat;
        public float Duration;
        public int Price;

        public bool IsBuff => Kind != ConsumableKind.HealHp && Kind != ConsumableKind.HealMp;

        /// <summary>The shop (잡화상) only stocks HP and buff grades 5 … <see cref="ConsumableCatalog.ShopBestGrade"/>.</summary>
        public bool SoldInShop => !IsBuff || Grade >= ConsumableCatalog.ShopBestGrade;

        /// <summary>Short Korean effect line for shop/bag rows.</summary>
        public string Describe()
        {
            switch (Kind)
            {
                case ConsumableKind.HealHp: return $"HP {Flat:0} 회복";
                case ConsumableKind.Strength: return $"공격력 +{Magnitude * 100f:0}% · {Duration:0}초";
                case ConsumableKind.Accuracy: return $"명중 +{Magnitude * 100f:0}% · {Duration:0}초";
                case ConsumableKind.Evasion: return $"회피 +{Magnitude * 100f:0}% · {Duration:0}초";
                case ConsumableKind.Defense: return $"방어력 +{Magnitude * 100f:0}% · {Duration:0}초";
                default: return "";
            }
        }
    }

    /// <summary>
    /// Fixed consumable table (잡화상). Buff potion values by grade, index 0 = grade 1 (best):
    /// the better the grade, the stronger, longer and pricier.
    /// </summary>
    public static class ConsumableCatalog
    {
        public const string HpPotion = "pot_hp";
        /// <summary>HP 물약 heals this fixed amount (not a share of max HP).</summary>
        public const float HpPotionHeal = 150f;

        private static readonly float[] Durations = { 300f, 180f, 120f, 90f, 60f };
        private static readonly int[] Prices = { 1500, 600, 250, 100, 40 };
        private static readonly float[] StrengthBy = { 0.25f, 0.17f, 0.12f, 0.08f, 0.05f };
        private static readonly float[] AccuracyBy = { 0.20f, 0.14f, 0.10f, 0.07f, 0.04f };
        private static readonly float[] EvasionBy = { 0.15f, 0.11f, 0.08f, 0.05f, 0.03f };
        private static readonly float[] DefenseBy = { 0.35f, 0.25f, 0.18f, 0.12f, 0.08f };

        private static readonly List<ConsumableDef> AllDefs = Build();
        private static readonly Dictionary<string, ConsumableDef> ById = Index(AllDefs);
        private static readonly List<ConsumableDef> ShopDefs = AllDefs.FindAll(d => d.SoldInShop);

        /// <summary>Shop order: HP, then each buff family from grade 5 to 1.</summary>
        public static IReadOnlyList<ConsumableDef> All => AllDefs;

        /// <summary>Best buff grade the shop sells (grades 2 and 1 are not for sale).</summary>
        public const int ShopBestGrade = 3;

        /// <summary>What the 잡화상 sells, in shop order.</summary>
        public static IReadOnlyList<ConsumableDef> ShopStock => ShopDefs;

        /// <summary>Stock of a 잡화상 whose best buff grade is <paramref name="bestGrade"/> (HP, then grades 5 … best).</summary>
        public static List<ConsumableDef> ShopStockFor(int bestGrade) =>
            ShopDefs.FindAll(d => !d.IsBuff || d.Grade >= Math.Max(ShopBestGrade, bestGrade));

        private static readonly ConsumableKind[] BuffKinds =
            { ConsumableKind.Strength, ConsumableKind.Accuracy, ConsumableKind.Evasion, ConsumableKind.Defense };

        /// <summary>
        /// Raid clear potions (the only source of grades 2 and 1): <paramref name="grade2Count"/> grade-2 buff potions of
        /// random families, plus one grade-1 potion with <paramref name="grade1Chance"/>. Same ids are merged.
        /// </summary>
        public static List<ConsumableStack> RollRaidPotions(Combat.IRandomSource rng, int grade2Count, float grade1Chance)
        {
            var result = new List<ConsumableStack>();
            void Add(int grade)
            {
                int k = Math.Min(BuffKinds.Length - 1, (int)(rng.NextFloat() * BuffKinds.Length));
                string id = BuffId(BuffKinds[k], grade);
                var stack = result.Find(s => s.Id == id);
                if (stack != null) stack.Count++;
                else result.Add(new ConsumableStack { Id = id, Count = 1 });
            }
            for (int i = 0; i < grade2Count; i++) Add(2);
            if (grade1Chance > 0f && rng.NextFloat() < grade1Chance) Add(1);
            return result;
        }

        public static ConsumableDef Find(string id) => id != null && ById.TryGetValue(id, out var d) ? d : null;

        public static string BuffId(ConsumableKind kind, int grade) => $"pot_{Key(kind)}_{grade}";

        private static List<ConsumableDef> Build()
        {
            var list = new List<ConsumableDef>
            {
                new ConsumableDef { Id = HpPotion, Name = "HP 물약", Kind = ConsumableKind.HealHp, Flat = HpPotionHeal, Price = 15 },
            };
            AddFamily(list, ConsumableKind.Strength, "힘의 물약", StrengthBy);
            AddFamily(list, ConsumableKind.Accuracy, "명중의 물약", AccuracyBy);
            AddFamily(list, ConsumableKind.Evasion, "회피의 물약", EvasionBy);
            AddFamily(list, ConsumableKind.Defense, "방어의 물약", DefenseBy);
            return list;
        }

        private static void AddFamily(List<ConsumableDef> list, ConsumableKind kind, string name, float[] magnitudes)
        {
            for (int grade = 5; grade >= 1; grade--)
                list.Add(new ConsumableDef
                {
                    Id = BuffId(kind, grade), Name = $"{name} {grade}등급", Kind = kind, Grade = grade,
                    Magnitude = magnitudes[grade - 1], Duration = Durations[grade - 1], Price = Prices[grade - 1],
                });
        }

        private static string Key(ConsumableKind kind)
        {
            switch (kind)
            {
                case ConsumableKind.Strength: return "str";
                case ConsumableKind.Accuracy: return "acc";
                case ConsumableKind.Evasion: return "eva";
                case ConsumableKind.Defense: return "def";
                case ConsumableKind.HealMp: return "mp";
                default: return "hp";
            }
        }

        private static Dictionary<string, ConsumableDef> Index(List<ConsumableDef> defs)
        {
            var d = new Dictionary<string, ConsumableDef>();
            foreach (var def in defs) d[def.Id] = def;
            return d;
        }
    }
}
