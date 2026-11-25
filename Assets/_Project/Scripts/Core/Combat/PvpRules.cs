using System;

namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// PvP (character vs character of another side). PvP 공격력 raises and PvP 방어력 lowers the damage of such hits only:
    /// scale = 1 + PvP 공격력 − PvP 방어력 (at least <see cref="MinScale"/>). Monsters never use it.
    /// </summary>
    public static class PvpRules
    {
        public const float MinScale = 0.1f;
        /// <summary>적대 플레이어 appear only in hunting spots of this level and above (초보 보호).</summary>
        public const int MinHostileLevel = 10;

        public static float DamageScale(float pvpAttack, float pvpDefense) => Math.Max(MinScale, 1f + pvpAttack - pvpDefense);

        /// <summary>True when both sides are characters (not monsters) on different sides.</summary>
        public static bool IsPvp(bool attackerIsCharacter, bool defenderIsCharacter, bool sameSide) =>
            attackerIsCharacter && defenderIsCharacter && !sameSide;

        /// <summary>A hunting spot of <paramref name="spotLevel"/> holds one 적대 플레이어 from <see cref="MinHostileLevel"/>.</summary>
        public static bool SpotHasHostile(int spotLevel) => spotLevel >= MinHostileLevel;
    }
}
