namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// Fixed identity of an AI 다른 플레이어. It follows from the hunting spot and the side only, so the same opponent comes
    /// back after dying, despawning or restarting the game. Names repeat between spots: tell opponents apart by <see cref="Id"/>.
    /// The Id is unique only while there is one hunting spot per level. Name and class are derived, so they change if the
    /// class list changes: a saved record must keep its own copy of them next to the Id.
    /// </summary>
    public readonly struct FieldPlayerIdentity
    {
        private static readonly string[] HostileNames = { "붉은송곳니", "검은까마귀", "흑철", "핏빛달", "그림자칼", "독사", "잿빛늑대", "폭풍도끼" };
        private static readonly string[] FriendlyNames = { "푸른바람", "햇살", "들꽃", "은방울", "새벽별", "솔향", "하늘빛", "봄비" };

        /// <summary>Stable key ("rival:12" / "ally:12"). Do not change the format: it identifies opponents across sessions.</summary>
        public readonly string Id;
        public readonly string Nickname;
        /// <summary>Index into the class list.</summary>
        public readonly int ClassSlot;

        private FieldPlayerIdentity(string id, string nickname, int classSlot)
        {
            Id = id;
            Nickname = nickname;
            ClassSlot = classSlot;
        }

        public static FieldPlayerIdentity For(int spotLevel, bool hostile, int classCount)
        {
            var names = hostile ? HostileNames : FriendlyNames;
            return new FieldPlayerIdentity(
                (hostile ? "rival:" : "ally:") + spotLevel,
                names[(spotLevel + 1) % names.Length],
                (spotLevel * 7 + (hostile ? 3 : 0)) % classCount);
        }
    }
}
