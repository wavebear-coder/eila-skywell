using System;

namespace ProjectJ.Core.Raid
{
    /// <summary>Where the weekly lockout persists (PlayerPrefs now, save file in Phase 6).</summary>
    public interface ILockoutStore
    {
        string WeekKey { get; set; }
        int Clears { get; set; }
    }

    public sealed class MemoryLockoutStore : ILockoutStore
    {
        public string WeekKey { get; set; } = "";
        public int Clears { get; set; }
    }

    /// <summary>GDD §9 weekly reward limit: N rewarded clears per week; the week starts Monday 00:00 local time.</summary>
    public sealed class WeeklyLockout
    {
        public const int DefaultClearsPerWeek = 3;

        private readonly ILockoutStore _store;
        private readonly Func<DateTime> _now;

        public int ClearsPerWeek { get; }

        public WeeklyLockout(ILockoutStore store, Func<DateTime> now, int clearsPerWeek = DefaultClearsPerWeek)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _now = now ?? (() => DateTime.Now);
            ClearsPerWeek = Math.Max(1, clearsPerWeek);
        }

        public static DateTime WeekStart(DateTime time)
        {
            int sinceMonday = ((int)time.DayOfWeek + 6) % 7;
            return time.Date.AddDays(-sinceMonday);
        }

        public static string WeekKeyFor(DateTime time) => WeekStart(time).ToString("yyyyMMdd");

        public DateTime NextReset => WeekStart(_now()).AddDays(7);

        public int ClearsThisWeek
        {
            get
            {
                Roll();
                return _store.Clears;
            }
        }

        public int Remaining => Math.Max(0, ClearsPerWeek - ClearsThisWeek);

        /// <summary>Consumes one rewarded clear. Returns false if none remain this week.</summary>
        public bool TryConsume()
        {
            if (Remaining <= 0) return false;
            _store.Clears = _store.Clears + 1;
            return true;
        }

        private void Roll()
        {
            string key = WeekKeyFor(_now());
            if (_store.WeekKey == key) return;
            _store.WeekKey = key;
            _store.Clears = 0;
        }
    }
}
