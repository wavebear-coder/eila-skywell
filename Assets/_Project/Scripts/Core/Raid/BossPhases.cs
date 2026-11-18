namespace ProjectJ.Core.Raid
{
    public enum BossPhase
    {
        One = 1,
        Two = 2,
        Three = 3,
    }

    /// <summary>
    /// GDD §9 모르겐: P1 (&gt;70% HP) basics + tank threat · P2 (≤70%) ground hazards + split adds ·
    /// P3 (≤35%) raid-wide pulses and an enrage timer.
    /// </summary>
    public static class BossPhaseRules
    {
        public const float PhaseTwoAt = 0.70f;
        public const float PhaseThreeAt = 0.35f;
        /// <summary>Seconds in phase 3 before enrage.</summary>
        public const float EnrageAfter = 60f;
        public const float EnrageDamageMultiplier = 1.5f;

        /// <summary>Phases never go back, even if the boss heals.</summary>
        public static BossPhase PhaseFor(float healthFraction, BossPhase current)
        {
            var byHealth = healthFraction <= PhaseThreeAt ? BossPhase.Three
                : healthFraction <= PhaseTwoAt ? BossPhase.Two
                : BossPhase.One;
            return byHealth > current ? byHealth : current;
        }

        public static bool IsEnraged(BossPhase phase, float secondsInPhaseThree) =>
            phase == BossPhase.Three && secondsInPhaseThree >= EnrageAfter;
    }
}
