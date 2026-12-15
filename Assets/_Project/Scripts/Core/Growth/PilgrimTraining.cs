using ProjectJ.Core.Items;

namespace ProjectJ.Core.Growth
{
    public enum TrainResult
    {
        Trained,
        MaxReached,
        LevelTooLow,
        NotEnoughGold,
    }

    /// <summary>
    /// 순례 단련 (골드 소비처 A): per character, 0~100 단계. Each 단계 adds +0.1% 공격력 · 방어력 · 최대 HP, but only against
    /// field monsters (boss, 레이드, 각성 보스 and PvP are excluded — same approach as <c>ClassBalance</c>).
    /// 5 구간 × 20 단계; a 구간 opens at Lv.30 · 45 · 60 · 75 · 90. Price per 단계 is fixed per 구간.
    /// </summary>
    public static class PilgrimTraining
    {
        public const int MaxSteps = 100;
        public const int StepsPerBand = 20;
        public const int BandCount = 5;
        /// <summary>+0.1% per 단계 for each of 공격력 · 방어력 · 최대 HP (max +10%).</summary>
        public const float PerStep = 0.001f;

        private static readonly int[] UnlockLevels = { 30, 45, 60, 75, 90 };
        /// <summary>골드 per 단계 in each 구간 (기획서 ×2: 총 824M).</summary>
        private static readonly int[] BandPrice = { 3_000_000, 6_000_000, 7_800_000, 11_400_000, 13_000_000 };

        public static int Clamp(int steps) => steps < 0 ? 0 : steps > MaxSteps ? MaxSteps : steps;

        /// <summary>구간 (0..4) a 단계 (1..100) belongs to.</summary>
        public static int BandOf(int step) => (System.Math.Max(1, System.Math.Min(MaxSteps, step)) - 1) / StepsPerBand;

        /// <summary>Character level needed to buy 단계 <paramref name="step"/> (1..100).</summary>
        public static int RequiredLevel(int step) => UnlockLevels[BandOf(step)];

        /// <summary>골드 to buy 단계 <paramref name="step"/> (1..100).</summary>
        public static int PriceOf(int step) => BandPrice[BandOf(step)];

        public static long TotalCost()
        {
            long total = 0;
            for (int s = 1; s <= MaxSteps; s++) total += PriceOf(s);
            return total;
        }

        /// <summary>Fraction added to 공격력 · 방어력 · 최대 HP by <paramref name="steps"/> 단계 (0.1 = +10%).</summary>
        public static float Bonus(int steps) => Clamp(steps) * PerStep;

        /// <summary>Multiplier on damage taken from field monsters that stands in for the 최대 HP bonus (more HP = longer to die).</summary>
        public static float HpDamageScale(int steps) => 1f / (1f + Bonus(steps));

        /// <summary>What buying the next 단계 would do (without paying).</summary>
        public static TrainResult Check(CharacterProgress progress, Inventory bag)
        {
            int next = Clamp(progress.Training) + 1;
            if (progress.Training >= MaxSteps) return TrainResult.MaxReached;
            if (progress.Level < RequiredLevel(next)) return TrainResult.LevelTooLow;
            if (bag == null || bag.Gold < PriceOf(next)) return TrainResult.NotEnoughGold;
            return TrainResult.Trained;
        }

        /// <summary>Buys the next 단계: checks, pays gold, raises <see cref="CharacterProgress.Training"/> by one.</summary>
        public static TrainResult TryTrain(CharacterProgress progress, Inventory bag)
        {
            var check = Check(progress, bag);
            if (check != TrainResult.Trained) return check;
            int next = Clamp(progress.Training) + 1;
            if (!bag.TrySpendGold(PriceOf(next))) return TrainResult.NotEnoughGold;
            progress.Training = next;
            return TrainResult.Trained;
        }
    }
}
