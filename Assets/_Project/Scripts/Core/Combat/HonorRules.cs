using System;

namespace ProjectJ.Core.Combat
{
    /// <summary>One paid PvP kill, kept in the save so the hourly limit survives a restart.</summary>
    [Serializable]
    public sealed class HonorAward
    {
        public string OpponentId;
        /// <summary>UTC time in unix seconds.</summary>
        public long At;
    }

    /// <summary>명예: paid for the player's own kills of a 적대 플레이어.</summary>
    public static class HonorRules
    {
        public const int BaseReward = 10;
        public const int MinReward = 1;
        /// <summary>Paid kills of the same opponent within <see cref="WindowSeconds"/>.</summary>
        public const int MaxPaidPerOpponent = 3;
        public const long WindowSeconds = 3600;

        /// <summary>10 + (상대 레벨 − 내 레벨), at least 1.</summary>
        public static int Reward(int opponentLevel, int myLevel) => Math.Max(MinReward, BaseReward + opponentLevel - myLevel);
    }
}
