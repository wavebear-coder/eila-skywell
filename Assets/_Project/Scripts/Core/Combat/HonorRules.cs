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

    /// <summary>Where a PvP kill happened. Not saved.</summary>
    public enum HonorSource
    {
        /// <summary>일반 필드 PK: pays no 명예.</summary>
        FieldPk,
        /// <summary>PvP 경기장 (content not built yet).</summary>
        Arena,
        /// <summary>길드전 (content not built yet).</summary>
        GuildWar,
    }

    /// <summary>
    /// 명예: earned only in dedicated PvP content, never from 필드 PK. The amount and hourly limit below are the first
    /// design and apply to whatever content uses the entry point until it gets rules of its own.
    /// </summary>
    public static class HonorRules
    {
        /// <summary>Allow list: a source not named here pays nothing.</summary>
        public static bool Pays(HonorSource source) => source == HonorSource.Arena || source == HonorSource.GuildWar;

        public const int BaseReward = 10;
        public const int MinReward = 1;
        /// <summary>Paid kills of the same opponent within <see cref="WindowSeconds"/>.</summary>
        public const int MaxPaidPerOpponent = 3;
        public const long WindowSeconds = 3600;

        /// <summary>10 + (상대 레벨 − 내 레벨), at least 1.</summary>
        public static int Reward(int opponentLevel, int myLevel) => Math.Max(MinReward, BaseReward + opponentLevel - myLevel);
    }
}
