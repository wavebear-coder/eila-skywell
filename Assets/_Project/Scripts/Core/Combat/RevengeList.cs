using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Combat
{
    /// <summary>
    /// One opponent who killed the player. Name, class and level are copied at that time: they are derived from game data
    /// and could differ later.
    /// </summary>
    [Serializable]
    public sealed class RevengeEntry
    {
        public string OpponentId;
        public string Nickname;
        public string ClassName;
        /// <summary>Level of the opponent's hunting spot.</summary>
        public int Level;
        /// <summary>UTC time in unix seconds.</summary>
        public long KilledAt;
    }

    /// <summary>복수 목록: the latest <see cref="MaxEntries"/> opponents who killed the player, newest first.</summary>
    [Serializable]
    public sealed class RevengeList
    {
        public const int MaxEntries = 10;
        public List<RevengeEntry> Entries = new List<RevengeEntry>();

        /// <summary>The same opponent again moves to the top. Without an id nothing is recorded.</summary>
        public void Record(RevengeEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.OpponentId)) return;
            Entries.RemoveAll(e => e.OpponentId == entry.OpponentId);
            Entries.Insert(0, entry);
            Trim();
        }

        /// <summary>Drops broken entries from a loaded file.</summary>
        public void Sanitize()
        {
            if (Entries == null) Entries = new List<RevengeEntry>();
            Entries.RemoveAll(e => e == null || string.IsNullOrEmpty(e.OpponentId));
            Trim();
        }

        private void Trim()
        {
            if (Entries.Count > MaxEntries) Entries.RemoveRange(MaxEntries, Entries.Count - MaxEntries);
        }
    }
}
