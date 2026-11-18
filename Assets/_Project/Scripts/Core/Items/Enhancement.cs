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
        public readonly int Shards;
        /// <summary>균열 핵 — raid material required for +11 and above (Phase 5 source).</summary>
        public readonly int Cores;

        public EnhanceStep(int targetLevel, float baseChance, float pityPerFailure, int gold, int shards, int cores)
        {
            TargetLevel = targetLevel;
            BaseChance = baseChance;
            PityPerFailure = pityPerFailure;
            Gold = gold;
            Shards = shards;
            Cores = cores;
        }

        /// <summary>Chance including pity, capped at 100%.</summary>
        public float ChanceWith(int failures) =>
            failures >= GuaranteedAfter ? 1f : Math.Min(1f, BaseChance + PityPerFailure * Math.Max(0, failures));

        /// <summary>Failures after which success is guaranteed (하한 보장).</summary>
        public int GuaranteedAfter => BaseChance >= 1f ? 0 : (int)Math.Ceiling((1f - BaseChance) / PityPerFailure - 1e-4f);
    }

    /// <summary>
    /// GDD §8: +0 → +15, no item destruction. Failure consumes materials only and raises the next chance by
    /// <see cref="PityFactor"/> × the base chance, so every stage has a guaranteed ceiling. All numbers are shown in the UI.
    /// </summary>
    public static class Enhancement
    {
        public const int MaxLevel = 15;
        /// <summary>Pity per failure as a fraction of the base chance (Phase 6 balance: 0.5 → 0.3).</summary>
        public const float PityFactor = 0.3f;

        // Target level 1..15: base chance, base gold, shards, cores.
        private static readonly (float chance, int gold, int shards, int cores)[] Table =
        {
            (1.00f, 50, 1, 0), (0.95f, 80, 1, 0), (0.90f, 120, 2, 0), (0.85f, 170, 2, 0), (0.80f, 230, 3, 0),
            (0.70f, 320, 4, 0), (0.60f, 430, 5, 0), (0.50f, 560, 6, 0), (0.40f, 720, 8, 0), (0.30f, 900, 10, 0),
            (0.25f, 1200, 12, 1), (0.20f, 1500, 14, 1), (0.15f, 1900, 16, 2), (0.10f, 2400, 18, 2), (0.05f, 3000, 20, 3),
        };

        /// <summary>Main-stat bonus per stage reached: +5% (1–5), +8% (6–10), +12% (11–15).</summary>
        public static float StageBonus(int stage) => stage <= 0 ? 0f : stage <= 5 ? 0.05f : stage <= 10 ? 0.08f : 0.12f;

        /// <summary>Main-stat multiplier at an enhancement level (+15 = ×2.25).</summary>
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
            return new EnhanceStep(currentLevel + 1, row.chance, row.chance * PityFactor, gold, row.shards, row.cores);
        }

        public static EnhanceOutcome CanAttempt(ItemInstance item, Inventory bag)
        {
            if (item == null || bag == null) return EnhanceOutcome.NotFound;
            if (item.Enhance >= MaxLevel) return EnhanceOutcome.MaxLevel;
            var step = StepFor(item.Enhance, item.ItemLevel);
            if (bag.Gold < step.Gold) return EnhanceOutcome.NotEnoughGold;
            if (bag.Shards < step.Shards) return EnhanceOutcome.NotEnoughShards;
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
            bag.Spend(step.Gold, step.Shards, step.Cores);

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
