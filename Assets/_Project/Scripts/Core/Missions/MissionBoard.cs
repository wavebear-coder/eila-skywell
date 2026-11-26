using System;
using ProjectJ.Core.Cosmetics;

namespace ProjectJ.Core.Missions
{
    /// <summary>What a 과제 counts.</summary>
    public enum MissionGoal
    {
        KillMonsters = 0,
        Enhance = 1,
        Dismantle = 2,
        PetDungeon = 3,
        Raid = 4,
        UsePotions = 5,
        /// <summary>Daily 과제 completed (for a weekly 과제).</summary>
        DailyDone = 6,
    }

    public readonly struct MissionDef
    {
        public readonly MissionGoal Goal;
        public readonly int Target;
        public readonly string Name;

        public MissionDef(MissionGoal goal, int target, string name)
        {
            Goal = goal;
            Target = target;
            Name = name;
        }
    }

    /// <summary>
    /// 일일 · 주간 과제 rules. Daily: 3 offers a day (one per 뽑기권 kind), the player picks one, finishing it pays 1 뽑기권.
    /// Weekly: 3 fixed 과제, 1 뽑기권 each. Days reset at local midnight, weeks on Monday 00:00 (same as the raid lockout).
    /// </summary>
    public static class MissionRules
    {
        public const int DailyOffers = 3;
        public const int TicketReward = 1;

        /// <summary>
        /// Each finishes within ~15 minutes of normal play (GrowthPace: 10 s a kill → 90 kills; 20% gear drop → ~18 items).
        /// </summary>
        public static readonly MissionDef[] DailyPool =
        {
            new MissionDef(MissionGoal.KillMonsters, 80, "몬스터 80마리 처치"),
            new MissionDef(MissionGoal.Enhance, 5, "장비 강화 5회 시도"),
            new MissionDef(MissionGoal.Dismantle, 12, "장비 12개 분해"),
            new MissionDef(MissionGoal.PetDungeon, 1, "펫 경험치 던전 1회 클리어"),
            new MissionDef(MissionGoal.UsePotions, 10, "물약 10개 사용"),
            new MissionDef(MissionGoal.KillMonsters, 50, "몬스터 50마리 처치"),
        };

        /// <summary>Weekly 과제; index i pays a <see cref="GachaBanner"/> i 뽑기권 (코스튬 · 탈것 · 펫).</summary>
        public static readonly MissionDef[] Weekly =
        {
            new MissionDef(MissionGoal.KillMonsters, 2000, "몬스터 2,000마리 처치"),
            new MissionDef(MissionGoal.Raid, 2, "레이드 2회 클리어"),
            new MissionDef(MissionGoal.DailyDone, 5, "일일 과제 5회 완료"),
        };

        public static string DayKeyFor(DateTime t) => t.Date.ToString("yyyyMMdd");

        public static string WeekKeyFor(DateTime t)
        {
            int sinceMonday = ((int)t.DayOfWeek + 6) % 7;
            return t.Date.AddDays(-sinceMonday).ToString("yyyyMMdd");
        }

        public static DateTime NextDay(DateTime now) => now.Date.AddDays(1);

        public static DateTime NextWeek(DateTime now)
        {
            int sinceMonday = ((int)now.DayOfWeek + 6) % 7;
            return now.Date.AddDays(7 - sinceMonday);
        }

        /// <summary>
        /// The day's 3 offers: distinct pool indexes picked from the day key, and which 뽑기권 each pays
        /// (one of each kind, order rotating by day).
        /// </summary>
        public static void DailyOffersFor(string dayKey, int[] pool, GachaBanner[] banners)
        {
            int seed = 17;
            foreach (char ch in dayKey ?? "") seed = unchecked(seed * 31 + ch);
            var rng = new Random(seed);
            var order = new int[DailyPool.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            int shift = rng.Next(3);
            for (int i = 0; i < DailyOffers; i++)
            {
                pool[i] = order[i];
                banners[i] = (GachaBanner)((i + shift) % 3);
            }
        }
    }

    public enum ClaimResult
    {
        Claimed,
        NotDone,
        AlreadyClaimed,
        NotChosen,
    }

    /// <summary>
    /// The account's 과제 progress (saved with the server account, so every character of a server shares it — like the
    /// 뽑기권 it pays). Call <see cref="Roll"/> with the current time before reading.
    /// </summary>
    [Serializable]
    public sealed class MissionBoard
    {
        public string DayKey = "";
        /// <summary>Picked offer (0..2) today, -1 = not chosen yet.</summary>
        public int DailyChosen = -1;
        public int DailyProgress;
        public bool DailyClaimed;

        public string WeekKey = "";
        public int[] WeeklyProgress = new int[3];
        public bool[] WeeklyClaimed = new bool[3];

        [NonSerialized] private int[] _offers;
        [NonSerialized] private GachaBanner[] _banners;
        [NonSerialized] private string _offersFor;

        public event Action Changed;

        /// <summary>Resets the day / week when the date moved on. Returns true when something reset.</summary>
        public bool Roll(DateTime now)
        {
            bool changed = false;
            string day = MissionRules.DayKeyFor(now);
            if (DayKey != day)
            {
                DayKey = day;
                DailyChosen = -1;
                DailyProgress = 0;
                DailyClaimed = false;
                changed = true;
            }
            string week = MissionRules.WeekKeyFor(now);
            if (WeekKey != week)
            {
                WeekKey = week;
                WeeklyProgress = new int[MissionRules.Weekly.Length];
                WeeklyClaimed = new bool[MissionRules.Weekly.Length];
                changed = true;
            }
            Sanitize();
            if (changed) Changed?.Invoke();
            return changed;
        }

        public void Sanitize()
        {
            int n = MissionRules.Weekly.Length;
            if (WeeklyProgress == null) WeeklyProgress = new int[n];
            if (WeeklyClaimed == null) WeeklyClaimed = new bool[n];
            if (WeeklyProgress.Length != n) Array.Resize(ref WeeklyProgress, n);
            if (WeeklyClaimed.Length != n) Array.Resize(ref WeeklyClaimed, n);
            if (DailyChosen < -1 || DailyChosen >= MissionRules.DailyOffers) DailyChosen = -1;
            DailyProgress = Math.Max(0, DailyProgress);
        }

        private void EnsureOffers()
        {
            if (_offers != null && _offersFor == DayKey) return;
            _offers = new int[MissionRules.DailyOffers];
            _banners = new GachaBanner[MissionRules.DailyOffers];
            MissionRules.DailyOffersFor(DayKey, _offers, _banners);
            _offersFor = DayKey;
        }

        public MissionDef DailyOffer(int index)
        {
            EnsureOffers();
            return MissionRules.DailyPool[_offers[index]];
        }

        public GachaBanner DailyBanner(int index)
        {
            EnsureOffers();
            return _banners[index];
        }

        public bool DailyDone => DailyChosen >= 0 && DailyProgress >= DailyOffer(DailyChosen).Target;
        public bool WeeklyDone(int i) => WeeklyProgress[i] >= MissionRules.Weekly[i].Target;

        /// <summary>Anything finished and not yet claimed (menu red dot).</summary>
        public bool HasClaimable
        {
            get
            {
                if (DailyDone && !DailyClaimed) return true;
                for (int i = 0; i < MissionRules.Weekly.Length; i++)
                    if (WeeklyDone(i) && !WeeklyClaimed[i]) return true;
                return false;
            }
        }

        /// <summary>Picks today's 과제 (once a day; the other two are locked until tomorrow).</summary>
        public bool ChooseDaily(int index)
        {
            if (DailyChosen >= 0 || index < 0 || index >= MissionRules.DailyOffers) return false;
            DailyChosen = index;
            DailyProgress = 0;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Counts <paramref name="amount"/> toward the chosen daily and every weekly 과제 of this goal.</summary>
        public void Record(MissionGoal goal, int amount = 1)
        {
            if (amount <= 0) return;
            Sanitize();
            bool changed = false;
            if (DailyChosen >= 0 && !DailyDone && DailyOffer(DailyChosen).Goal == goal)
            {
                DailyProgress = Math.Min(DailyOffer(DailyChosen).Target, DailyProgress + amount);
                changed = true;
            }
            for (int i = 0; i < MissionRules.Weekly.Length; i++)
            {
                var w = MissionRules.Weekly[i];
                if (w.Goal != goal || WeeklyProgress[i] >= w.Target) continue;
                WeeklyProgress[i] = Math.Min(w.Target, WeeklyProgress[i] + amount);
                changed = true;
            }
            if (changed) Changed?.Invoke();
        }

        public ClaimResult ClaimDaily(CosmeticCollection wallet)
        {
            if (DailyChosen < 0) return ClaimResult.NotChosen;
            if (DailyClaimed) return ClaimResult.AlreadyClaimed;
            if (!DailyDone) return ClaimResult.NotDone;
            DailyClaimed = true;
            wallet?.AddTickets(DailyBanner(DailyChosen), MissionRules.TicketReward);
            Record(MissionGoal.DailyDone);
            Changed?.Invoke();
            return ClaimResult.Claimed;
        }

        public ClaimResult ClaimWeekly(int index, CosmeticCollection wallet)
        {
            Sanitize();
            if (index < 0 || index >= MissionRules.Weekly.Length) return ClaimResult.NotDone;
            if (WeeklyClaimed[index]) return ClaimResult.AlreadyClaimed;
            if (!WeeklyDone(index)) return ClaimResult.NotDone;
            WeeklyClaimed[index] = true;
            wallet?.AddTickets((GachaBanner)index, MissionRules.TicketReward);
            Changed?.Invoke();
            return ClaimResult.Claimed;
        }
    }

    /// <summary>Game events report here; the running game forwards them to the account's <see cref="MissionBoard"/>.</summary>
    public static class MissionEvents
    {
        public static event Action<MissionGoal, int> Reported;

        public static void Report(MissionGoal goal, int amount = 1)
        {
            if (amount > 0) Reported?.Invoke(goal, amount);
        }
    }
}
