using System;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Items
{
    public enum EnhanceOutcome
    {
        Success,
        Failed,
        MaxLevel,
        NotEnoughGold,
        NotEnoughShards,
        NotEnoughCores,
        NotFound,
        NotEnoughScrolls,
    }

    /// <summary>강화 주문서 kinds: 무기 (weapon + offhand), 방어구 (helmet … boots), 장신구 (necklace, rings, bracelet).</summary>
    public enum EnhanceScroll
    {
        Weapon,
        Armor,
        Accessory,
    }

    /// <summary>
    /// 강화 주문서: an enhancement attempt uses the scrolls of the item's kind (1 for +1~5, 2 for +6~10, 3 for +11~15, 4 for +16~20).
    /// Scrolls are made from 파편 조각 (<see cref="ShardsPerScroll"/> each) anywhere — no NPC needed.
    /// </summary>
    public static class EnhanceScrolls
    {
        public const int ShardsPerScroll = 4;
        public static readonly EnhanceScroll[] All = { EnhanceScroll.Weapon, EnhanceScroll.Armor, EnhanceScroll.Accessory };

        public static EnhanceScroll For(ItemSlotType type)
        {
            switch (type)
            {
                case ItemSlotType.Weapon:
                case ItemSlotType.Offhand:
                    return EnhanceScroll.Weapon;
                case ItemSlotType.Necklace:
                case ItemSlotType.Ring:
                case ItemSlotType.Bracelet:
                    return EnhanceScroll.Accessory;
                default:
                    return EnhanceScroll.Armor;
            }
        }

        /// <summary>Tab label: 무기 / 방어구 / 장신구.</summary>
        public static string Category(EnhanceScroll kind) =>
            kind == EnhanceScroll.Weapon ? "무기" : kind == EnhanceScroll.Armor ? "방어구" : "장신구";

        public static string Name(EnhanceScroll kind) => $"{Category(kind)} 강화 주문서";

        /// <summary>Most scrolls of one kind the bag's 파편 조각 can make.</summary>
        public static int Craftable(Inventory bag) => bag == null ? 0 : bag.Shards / ShardsPerScroll;

        /// <summary>Turns 파편 조각 into <paramref name="count"/> scrolls of <paramref name="kind"/>. False when short.</summary>
        public static bool Craft(Inventory bag, EnhanceScroll kind, int count)
        {
            if (bag == null || count <= 0 || bag.Shards < count * ShardsPerScroll) return false;
            bag.Spend(0, count * ShardsPerScroll, 0);
            bag.AddScrolls(kind, count);
            return true;
        }

        // ---------- 오늘의 제작: finished scrolls without 파편, 5 a day (all kinds together, local midnight reset) ----------

        public const int DailyDirectCrafts = 5;

        public static string DayKey(DateTime time) => time.Date.ToString("yyyyMMdd");

        /// <summary>Direct crafts left today (rolls the counter over at local midnight).</summary>
        public static int DailyRemaining(Inventory bag, DateTime now)
        {
            if (bag == null) return 0;
            if (bag.ScrollDailyKey != DayKey(now)) return DailyDirectCrafts;
            return Math.Max(0, DailyDirectCrafts - bag.ScrollDailyCrafted);
        }

        /// <summary>Makes <paramref name="count"/> finished scrolls with no 파편 cost, within today's limit.</summary>
        public static bool CraftDaily(Inventory bag, EnhanceScroll kind, int count, DateTime now)
        {
            if (bag == null || count <= 0 || DailyRemaining(bag, now) < count) return false;
            string key = DayKey(now);
            if (bag.ScrollDailyKey != key)
            {
                bag.ScrollDailyKey = key;
                bag.ScrollDailyCrafted = 0;
            }
            bag.ScrollDailyCrafted += count;
            bag.AddScrolls(kind, count);
            return true;
        }

        // ---------- raid clear: scroll pool by party size, each scroll to a random member and kind ----------

        /// <summary>Scrolls a cleared raid pays out in total: 1인 3 · 2인 7 · 3인 10 · 4인 15.</summary>
        public static int RaidScrollPool(int players)
        {
            switch (Math.Max(1, Math.Min(4, players)))
            {
                case 1: return 3;
                case 2: return 7;
                case 3: return 10;
                default: return 15;
            }
        }

        /// <summary>
        /// 균등 랜덤 분배: every scroll of the pool goes to a uniformly random member, as a uniformly random kind.
        /// Result [member][kind index in <see cref="All"/>].
        /// </summary>
        public static int[][] DistributeRaidScrolls(int players, IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            players = Math.Max(1, Math.Min(4, players));
            var result = new int[players][];
            for (int i = 0; i < players; i++) result[i] = new int[All.Length];
            int pool = RaidScrollPool(players);
            for (int n = 0; n < pool; n++)
            {
                int who = Math.Min(players - 1, (int)(random.NextFloat() * players));
                int kind = Math.Min(All.Length - 1, (int)(random.NextFloat() * All.Length));
                result[who][kind]++;
            }
            return result;
        }
    }

    /// <summary>Cost and odds of one enhancement attempt (current level → current + 1).</summary>
    public readonly struct EnhanceStep
    {
        public readonly int TargetLevel;
        /// <summary>0..1 base success chance.</summary>
        public readonly float BaseChance;
        /// <summary>Added to the chance per consecutive failure at this item (실패 누적 보정).</summary>
        public readonly float PityPerFailure;
        public readonly int Gold;
        /// <summary>강화 주문서 of the item's kind used per attempt.</summary>
        public readonly int Scrolls;
        /// <summary>균열 핵 — raid material required for +11 and above (Phase 5 source).</summary>
        public readonly int Cores;

        public EnhanceStep(int targetLevel, float baseChance, float pityPerFailure, int gold, int scrolls, int cores)
        {
            TargetLevel = targetLevel;
            BaseChance = baseChance;
            PityPerFailure = pityPerFailure;
            Gold = gold;
            Scrolls = scrolls;
            Cores = cores;
        }

        /// <summary>Chance including pity, capped at 100%.</summary>
        public float ChanceWith(int failures) =>
            failures >= GuaranteedAfter ? 1f : Math.Min(1f, BaseChance + PityPerFailure * Math.Max(0, failures));

        /// <summary>Failures after which success is guaranteed (하한 보장).</summary>
        public int GuaranteedAfter => BaseChance >= 1f ? 0 : (int)Math.Ceiling((1f - BaseChance) / PityPerFailure - 1e-4f);
    }

    /// <summary>
    /// GDD §8: +0 → +20 anywhere (강화 탭, no NPC), paid with gold + 강화 주문서 (+ 균열 핵 from +11), no item destruction. Failure consumes materials only and raises the next chance by
    /// <see cref="PityFactor"/> × the base chance, so every stage has a guaranteed ceiling. All numbers are shown in the UI.
    /// </summary>
    public static class Enhancement
    {
        public const int MaxLevel = 20;
        /// <summary>Pity per failure as a fraction of the base chance (Phase 6 balance: 0.5 → 0.3).</summary>
        public const float PityFactor = 0.3f;

        // Target level 1..20: base chance, base gold, 강화 주문서 (= target level), cores.
        private static readonly (float chance, int gold, int scrolls, int cores)[] Table =
        {
            (1.00f, 5000, 1, 0), (0.95f, 8000, 2, 0), (0.90f, 12000, 3, 0), (0.85f, 17000, 4, 0), (0.80f, 23000, 5, 0),
            (0.70f, 32000, 6, 0), (0.60f, 43000, 7, 0), (0.50f, 56000, 8, 0), (0.40f, 72000, 9, 0), (0.30f, 90000, 10, 0),
            (0.25f, 120000, 11, 1), (0.20f, 150000, 12, 1), (0.15f, 190000, 13, 2), (0.10f, 240000, 14, 2), (0.05f, 300000, 15, 3),
            (0.04f, 360000, 16, 3), (0.04f, 430000, 17, 4), (0.02f, 510000, 18, 4), (0.02f, 600000, 19, 5), (0.02f, 700000, 20, 5),
        };

        /// <summary>Main-stat bonus per stage reached: +5% (1–5), +8% (6–10), +12% (11–15), +15% (16–20).</summary>
        public static float StageBonus(int stage) => stage <= 0 ? 0f : stage <= 5 ? 0.05f : stage <= 10 ? 0.08f : stage <= 15 ? 0.12f : 0.15f;

        /// <summary>Main-stat multiplier at an enhancement level (+15 = ×2.25, +20 = ×3.0).</summary>
        public static float MainMultiplier(int level)
        {
            float m = 1f;
            for (int s = 1; s <= Math.Min(level, MaxLevel); s++) m += StageBonus(s);
            return m;
        }

        /// <summary>Gold scales with item level (+5% per level above 1); materials do not.</summary>
        public static EnhanceStep StepFor(int currentLevel, int itemLevel)
        {
            if (currentLevel < 0 || currentLevel >= MaxLevel) throw new ArgumentOutOfRangeException(nameof(currentLevel));
            var row = Table[currentLevel];
            int gold = (int)Math.Round(row.gold * (1.0 + 0.05 * (Math.Max(1, itemLevel) - 1)), MidpointRounding.AwayFromZero);
            return new EnhanceStep(currentLevel + 1, row.chance, row.chance * PityFactor, gold, row.scrolls, row.cores);
        }

        public static EnhanceOutcome CanAttempt(ItemInstance item, Inventory bag)
        {
            if (item == null || bag == null) return EnhanceOutcome.NotFound;
            if (item.Enhance >= MaxLevel) return EnhanceOutcome.MaxLevel;
            var step = StepFor(item.Enhance, item.ItemLevel);
            if (bag.Gold < step.Gold) return EnhanceOutcome.NotEnoughGold;
            if (bag.ScrollsOf(EnhanceScrolls.For(item.SlotType)) < step.Scrolls) return EnhanceOutcome.NotEnoughScrolls;
            if (bag.RiftCores < step.Cores) return EnhanceOutcome.NotEnoughCores;
            return EnhanceOutcome.Success;
        }

        /// <summary>
        /// One attempt: pays the cost (success or not), rolls against base + pity. Success raises the level and
        /// clears the failure counter; failure keeps the item and increments it.
        /// </summary>
        public static EnhanceOutcome Attempt(ItemInstance item, Inventory bag, IRandomSource random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            var check = CanAttempt(item, bag);
            if (check != EnhanceOutcome.Success) return check;

            var step = StepFor(item.Enhance, item.ItemLevel);
            bag.Spend(step.Gold, 0, step.Cores);
            bag.AddScrolls(EnhanceScrolls.For(item.SlotType), -step.Scrolls);

            if (random.NextFloat() < step.ChanceWith(item.EnhanceFailures))
            {
                item.Enhance++;
                item.EnhanceFailures = 0;
                bag.NotifyChanged();
                return EnhanceOutcome.Success;
            }
            item.EnhanceFailures++;
            bag.NotifyChanged();
            return EnhanceOutcome.Failed;
        }
    }
}
