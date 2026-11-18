using System.Collections.Generic;

namespace ProjectJ.Core.AI
{
    public enum CompanionRole
    {
        Tank,
        MeleeDamage,
        RangedDamage,
        Healer,
    }

    /// <summary>Pure decision helpers for AI companions (GDD §9: tank = threat/position, dps = adds/hazards, healer = priority heals).</summary>
    public static class CompanionTactics
    {
        public const float HealThreshold = 0.75f;
        public const float EmergencyThreshold = 0.4f;

        /// <summary>Index of the living ally with the lowest health fraction below <paramref name="threshold"/>; -1 if none.</summary>
        public static int PickHealTarget(IReadOnlyList<float> healthFractions, IReadOnlyList<bool> alive, float threshold = HealThreshold)
        {
            int best = -1;
            float lowest = threshold;
            for (int i = 0; i < healthFractions.Count; i++)
            {
                if (alive != null && !alive[i]) continue;
                if (healthFractions[i] < lowest)
                {
                    lowest = healthFractions[i];
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Group heal when two or more allies are hurt, or one is in danger.</summary>
        public static bool ShouldGroupHeal(IReadOnlyList<float> healthFractions, IReadOnlyList<bool> alive)
        {
            int hurt = 0;
            for (int i = 0; i < healthFractions.Count; i++)
            {
                if (alive != null && !alive[i]) continue;
                if (healthFractions[i] < EmergencyThreshold) return true;
                if (healthFractions[i] < 0.7f) hurt++;
            }
            return hurt >= 2;
        }

        /// <summary>Damage dealers kill adds first; tanks and healers stay on the boss.</summary>
        public static bool PrefersAdds(CompanionRole role) => role == CompanionRole.MeleeDamage || role == CompanionRole.RangedDamage;

        /// <summary>Preferred distance from the target: melee closes in, ranged keeps most of its attack range.</summary>
        public static float PreferredDistance(CompanionRole role, float attackRange) =>
            role == CompanionRole.RangedDamage || role == CompanionRole.Healer ? attackRange * 0.8f : attackRange * 0.9f;
    }
}
