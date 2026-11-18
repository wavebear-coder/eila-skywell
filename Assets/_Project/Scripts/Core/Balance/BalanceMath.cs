using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;

namespace ProjectJ.Core.Balance
{
    /// <summary>Closed-form estimates used by the balance report (GDD §10 밸런스 시뮬레이터).</summary>
    public static class BalanceMath
    {
        /// <summary>Expected attempts for one enhancement stage including pity: Σ P(still failing before attempt k).</summary>
        public static double ExpectedAttempts(EnhanceStep step)
        {
            double expected = 0, stillFailing = 1;
            for (int failures = 0; failures <= step.GuaranteedAfter && stillFailing > 1e-12; failures++)
            {
                expected += stillFailing;
                stillFailing *= 1.0 - step.ChanceWith(failures);
            }
            return expected;
        }

        /// <summary>Expected basic-attack DPS against a defender (crit averaged, variance mean = 1).</summary>
        public static double BasicDps(CombatStats attacker, float defenderDefense)
        {
            double perHit = attacker.Attack * DamageCalculator.DefenseFactor(defenderDefense)
                            * (1.0 + Math.Max(0f, attacker.CritChance) * (Math.Max(1f, attacker.CritMultiplier) - 1.0));
            return perHit / Math.Max(0.05, attacker.AttackInterval);
        }

        public static double SecondsToKill(CombatStats attacker, float defenderHealth, float defenderDefense) =>
            defenderHealth / Math.Max(1e-6, BasicDps(attacker, defenderDefense));

        /// <summary>Kills of one monster type needed to go from <paramref name="level"/> to the next.</summary>
        public static int KillsForLevel(int level, int monsterExp, int monsterLevel)
        {
            int perKill = ExpReward.Scale(monsterExp, monsterLevel, level);
            return perKill <= 0 ? int.MaxValue : (int)Math.Ceiling(LevelCurve.ExpToNext(level) / (double)perKill);
        }
    }
}
