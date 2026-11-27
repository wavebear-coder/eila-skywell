using System;

namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// PvP (character vs character of another side). PvP 공격력 raises and PvP 방어력 lowers the damage of such hits only:
    /// scale = 1 + PvP 공격력 − PvP 방어력, kept within <see cref="MinScale"/>~<see cref="MaxScale"/>. Monsters never use it.
    /// </summary>
    public static class PvpRules
    {
        public const float MinScale = 0.3f;
        public const float MaxScale = 2.0f;
        /// <summary>Hunting spots of this level and above are PvP 구역 (적대 플레이어 appear); below is 안전 (초보 보호).</summary>
        public const int MinHostileLevel = 30;

        /// <summary>침입 경고: no answer within this long counts as 무시.</summary>
        public const float InvasionAnswerSeconds = 10f;
        /// <summary>침입 경고: how long the same opponent stays quiet (coming back, or after the second warning).</summary>
        public const float InvasionRewarnSeconds = 60f;

        /// <summary>연속 사망 보호: this many deaths by the same opponent within the window start the protection.</summary>
        public const int RepeatDeathCount = 2;
        public const float RepeatDeathWindowSeconds = 600f;
        public const float ProtectionSeconds = 300f;

        public static float DamageScale(float pvpAttack, float pvpDefense) =>
            Math.Min(MaxScale, Math.Max(MinScale, 1f + pvpAttack - pvpDefense));

        /// <summary>구역 등급: true = PvP 구역, false = 안전 구역 (no damage between players of different sides).</summary>
        public static bool SpotAllowsPvp(int spotLevel) => spotLevel >= MinHostileLevel;

        /// <summary>True when both sides are characters (not monsters) on different sides.</summary>
        public static bool IsPvp(bool attackerIsCharacter, bool defenderIsCharacter, bool sameSide) =>
            attackerIsCharacter && defenderIsCharacter && !sameSide;

        /// <summary>A hunting spot of <paramref name="spotLevel"/> holds one 적대 플레이어 from <see cref="MinHostileLevel"/>.</summary>
        public static bool SpotHasHostile(int spotLevel) => SpotAllowsPvp(spotLevel);
    }
}
