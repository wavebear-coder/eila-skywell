using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Raid;

namespace ProjectJ.Core.Cosmetics
{
    /// <summary>펫 경험치 아이템 (소 · 중 · 대): used from the 외형 window on the worn pet.</summary>
    public enum PetExpItem
    {
        Small,
        Medium,
        Large,
    }

    /// <summary>One 펫 경험치 던전 단계: entry level and reward odds.</summary>
    public readonly struct PetDungeonTier
    {
        public readonly int Index;
        public readonly int Level;
        /// <summary>펫 경험치 아이템 per clear.</summary>
        public readonly int ItemCount;
        /// <summary>Chance each item is 대 / 중 (else 소).</summary>
        public readonly float LargeChance, MediumChance;

        public PetDungeonTier(int index, int level, int itemCount, float largeChance, float mediumChance)
        {
            Index = index;
            Level = level;
            ItemCount = itemCount;
            LargeChance = largeChance;
            MediumChance = mediumChance;
        }

        public float SmallChance => Math.Max(0f, 1f - LargeChance - MediumChance);

        /// <summary>Average pet EXP of one clear.</summary>
        public float ExpectedExp =>
            ItemCount * (SmallChance * PetDungeonRules.ExpOf(PetExpItem.Small) + MediumChance * PetDungeonRules.ExpOf(PetExpItem.Medium) +
                         LargeChance * PetDungeonRules.ExpOf(PetExpItem.Large));
    }

    /// <summary>
    /// 펫 경험치 던전 (GDD §13): an instance with one straight corridor — <see cref="Monsters"/> monsters then a boss.
    /// Entry from Lv.15, a 단계 every 15 levels (15 · 30 · 45 · 60 · 75 · 90). Clearing (boss down) pays 펫 경험치
    /// 아이템; higher 단계 pay more items and a better chance of 대. <see cref="DailyEntries"/> rewarded clear a day,
    /// shared by every 단계 (a failed run doesn't use it).
    /// </summary>
    public static class PetDungeonRules
    {
        public const int Monsters = 14;
        public const int DailyEntries = 1;
        public const int FirstLevel = 15, LevelStep = 15, TierCount = 6;

        private static readonly int[] Exp = { 300, 1000, 3000 };

        public static readonly PetDungeonTier[] Tiers = BuildTiers();

        private static PetDungeonTier[] BuildTiers()
        {
            var t = new PetDungeonTier[TierCount];
            for (int i = 0; i < TierCount; i++)
                t[i] = new PetDungeonTier(i, FirstLevel + LevelStep * i, 3 + i, 0.05f + 0.05f * i, 0.3f);
            return t;
        }

        public static int ExpOf(PetExpItem item) => Exp[(int)item];

        public static string NameOf(PetExpItem item) =>
            item == PetExpItem.Small ? "펫 경험치 결정 (소)" : item == PetExpItem.Medium ? "펫 경험치 결정 (중)" : "펫 경험치 결정 (대)";

        /// <summary>The highest 단계 a character of <paramref name="level"/> may enter (−1 = none).</summary>
        public static int HighestFor(int level)
        {
            int best = -1;
            foreach (var t in Tiers) if (level >= t.Level) best = t.Index;
            return best;
        }

        /// <summary>Rolls one clear's items: counts of 소, 중, 대.</summary>
        public static int[] RollRewards(PetDungeonTier tier, IRandomSource rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var got = new int[3];
            for (int i = 0; i < tier.ItemCount; i++)
            {
                float r = rng.NextFloat();
                var item = r < tier.LargeChance ? PetExpItem.Large : r < tier.LargeChance + tier.MediumChance ? PetExpItem.Medium : PetExpItem.Small;
                got[(int)item]++;
            }
            return got;
        }
    }

    /// <summary>Daily reward limit (resets at local midnight). Uses an <see cref="ILockoutStore"/> with a day key.</summary>
    public sealed class DailyLockout
    {
        private readonly ILockoutStore _store;
        private readonly Func<DateTime> _now;

        public int ClearsPerDay { get; }

        public DailyLockout(ILockoutStore store, Func<DateTime> now, int clearsPerDay)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _now = now ?? (() => DateTime.Now);
            ClearsPerDay = Math.Max(1, clearsPerDay);
        }

        public static string DayKeyFor(DateTime time) => time.Date.ToString("yyyyMMdd");

        public DateTime NextReset => _now().Date.AddDays(1);

        public int Remaining
        {
            get
            {
                Roll();
                return Math.Max(0, ClearsPerDay - _store.Clears);
            }
        }

        public bool TryConsume()
        {
            if (Remaining <= 0) return false;
            _store.Clears = _store.Clears + 1;
            return true;
        }

        private void Roll()
        {
            string key = DayKeyFor(_now());
            if (_store.WeekKey == key) return;
            _store.WeekKey = key;
            _store.Clears = 0;
        }
    }
}
