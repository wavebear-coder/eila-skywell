using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    /// <summary>Account-wide bag (fixed capacity) plus currencies: gold and shard fragments (강화 재료).</summary>
    [Serializable]
    public sealed class Inventory
    {
        /// <summary>처음 가방 칸 수.</summary>
        public const int DefaultCapacity = 150;
        /// <summary>가방 확장 한도.</summary>
        public const int MaxCapacity = 550;
        /// <summary>가방 1칸 확장 비용 (샘결정).</summary>
        public const int ExpandCostPerSlot = 30;

        public int Capacity = DefaultCapacity;
        public List<ItemInstance> Items = new List<ItemInstance>();
        /// <summary>골드 보유량. long (int 상한 21억 초과 대비). 가산은 <see cref="SaturatingAdd"/>로 포화 처리.</summary>
        public long Gold;
        /// <summary>명예 (PvP currency, kept with 골드).</summary>
        public int Honor;
        /// <summary>Recent paid kills, for the hourly limit per opponent.</summary>
        public List<Combat.HonorAward> HonorLog = new List<Combat.HonorAward>();
        public int Shards;
        /// <summary>균열 핵: raid material for +11 and above (source arrives with raids).</summary>
        public int RiftCores;
        /// <summary>강화 주문서 (무기 · 방어구 · 장신구): one or more per enhancement attempt, see <see cref="EnhanceScrolls"/>.</summary>
        public int WeaponScrolls, ArmorScrolls, AccessoryScrolls;
        /// <summary>오늘의 주문서 제작 (파편 없이 바로 제작, 하루 <see cref="EnhanceScrolls.DailyDirectCrafts"/>장): day key yyyyMMdd + count that day.</summary>
        public string ScrollDailyKey = "";
        public int ScrollDailyCrafted;
        /// <summary>Stackable consumables (potions). Do not use bag slots.</summary>
        public List<ConsumableStack> Consumables = new List<ConsumableStack>();

        [field: NonSerialized] public event Action Changed;

        public bool IsFull => Items.Count >= Capacity;

        /// <summary>How many more slots can still be bought.</summary>
        public int ExpandableSlots => Math.Max(0, MaxCapacity - Capacity);

        /// <summary>
        /// 가방 확장: buys <paramref name="slots"/> slots (capped at <see cref="MaxCapacity"/>) for
        /// <see cref="ExpandCostPerSlot"/> 샘결정 each from <paramref name="wallet"/>. Returns the slots bought (0 = nothing spent).
        /// </summary>
        public int Expand(Cosmetics.CosmeticCollection wallet, int slots)
        {
            slots = BuySlots(ref Capacity, MaxCapacity, wallet, slots);
            if (slots > 0) Changed?.Invoke();
            return slots;
        }

        /// <summary>Shared by 가방 and 창고 확장: <see cref="ExpandCostPerSlot"/> 샘결정 a slot, capped at <paramref name="max"/>.</summary>
        internal static int BuySlots(ref int capacity, int max, Cosmetics.CosmeticCollection wallet, int slots)
        {
            if (wallet == null) return 0;
            slots = Math.Min(slots, Math.Max(0, max - capacity));
            if (slots <= 0 || wallet.Crystals < slots * ExpandCostPerSlot) return 0;
            wallet.AddCrystals(-slots * ExpandCostPerSlot);
            capacity += slots;
            return slots;
        }

        public bool TryAdd(ItemInstance item)
        {
            if (item == null || IsFull) return false;
            Items.Add(item);
            Changed?.Invoke();
            return true;
        }

        public ItemInstance Find(long uid) => Items.Find(i => i.Uid == uid);

        public bool Remove(long uid)
        {
            int index = Items.FindIndex(i => i.Uid == uid);
            if (index < 0) return false;
            Items.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        /// <summary>a + b, clamped to [0, long.MaxValue] — never wraps around.</summary>
        public static long SaturatingAdd(long a, long b)
        {
            if (b > 0 && a > long.MaxValue - b) return long.MaxValue;
            if (b == long.MinValue) return 0L;
            return Math.Max(0L, a + b);
        }

        public void AddCurrency(long gold, int shards, int cores = 0)
        {
            if (gold == 0 && shards == 0 && cores == 0) return;
            Gold = SaturatingAdd(Gold, gold);
            Shards = Math.Max(0, Shards + shards);
            RiftCores = Math.Max(0, RiftCores + cores);
            Changed?.Invoke();
        }

        public int ScrollsOf(EnhanceScroll kind) =>
            kind == EnhanceScroll.Weapon ? WeaponScrolls : kind == EnhanceScroll.Armor ? ArmorScrolls : AccessoryScrolls;

        /// <summary>Adds (or, negative, removes) 강화 주문서 of one kind. Clamped at zero.</summary>
        public void AddScrolls(EnhanceScroll kind, int count)
        {
            if (count == 0) return;
            int next = Math.Max(0, ScrollsOf(kind) + count);
            if (kind == EnhanceScroll.Weapon) WeaponScrolls = next;
            else if (kind == EnhanceScroll.Armor) ArmorScrolls = next;
            else AccessoryScrolls = next;
            Changed?.Invoke();
        }

        /// <summary>Removes currencies (callers check affordability first). Clamped at zero.</summary>
        public void Spend(long gold, int shards, int cores)
        {
            Gold = SaturatingAdd(Gold, gold == long.MinValue ? 0 : -gold);
            Shards = Math.Max(0, Shards - shards);
            RiftCores = Math.Max(0, RiftCores - cores);
            Changed?.Invoke();
        }

        /// <summary>Sells one unlocked item (only the 잡화상 calls this — selling happens in town).</summary>
        public bool Sell(long uid)
        {
            var item = Find(uid);
            if (item == null || item.Locked) return false;
            Items.Remove(item);
            Gold = SaturatingAdd(Gold, item.SellPrice);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Rolls the 분해 파편 chance (tests swap in a fixed source).</summary>
        public static Combat.IRandomSource DismantleRandom { get; set; } = new Combat.SystemRandomSource();

        public bool Dismantle(long uid) => Dismantle(uid, out _);

        /// <summary>분해: removes the item; <paramref name="shards"/> = what the 50% roll gave (0 or 1).</summary>
        public bool Dismantle(long uid, out int shards, Combat.IRandomSource random = null)
        {
            shards = 0;
            var item = Find(uid);
            if (item == null || item.Locked) return false;
            Items.Remove(item);
            shards = ItemInstance.RollDismantleShards(random ?? DismantleRandom);
            Shards += shards;
            Changed?.Invoke();
            Missions.MissionEvents.Report(Missions.MissionGoal.Dismantle);
            return true;
        }

        /// <summary>
        /// Unlocked bag items whose grade is ticked in <paramref name="grades"/> (index = (int)ItemGrade), minus those
        /// <paramref name="keep"/> protects (the game passes "better than what the character wears").
        /// </summary>
        public List<ItemInstance> BulkCandidates(bool[] grades, Predicate<ItemInstance> keep = null)
        {
            var list = new List<ItemInstance>();
            if (grades == null) return list;
            foreach (var item in Items)
            {
                int g = (int)item.Grade;
                if (item.Locked || g < 0 || g >= grades.Length || !grades[g]) continue;
                if (keep != null && keep(item)) continue;
                list.Add(item);
            }
            return list;
        }

        /// <summary>일괄 판매: sells every candidate (see <see cref="BulkCandidates"/>). Returns (count, gold).</summary>
        public (int count, long gold) SellAll(bool[] grades, Predicate<ItemInstance> keep = null)
        {
            var list = BulkCandidates(grades, keep);
            long gold = 0;
            foreach (var item in list)
            {
                Items.Remove(item);
                gold += item.SellPrice;
            }
            Gold = SaturatingAdd(Gold, gold);
            if (list.Count > 0) Changed?.Invoke();
            return (list.Count, gold);
        }

        /// <summary>일괄 분해: dismantles every candidate. Returns (count, shards).</summary>
        public (int count, int shards) DismantleAll(bool[] grades, Predicate<ItemInstance> keep = null, Combat.IRandomSource random = null)
        {
            var list = BulkCandidates(grades, keep);
            int shards = 0;
            foreach (var item in list)
            {
                Items.Remove(item);
                shards += ItemInstance.RollDismantleShards(random ?? DismantleRandom);
            }
            Shards += shards;
            if (list.Count > 0) Changed?.Invoke();
            Missions.MissionEvents.Report(Missions.MissionGoal.Dismantle, list.Count);
            return (list.Count, shards);
        }

        /// <summary>정렬: grade (best first), slot type, item level (high first), enhancement, then pickup order.</summary>
        public void SortItems()
        {
            Items.Sort(Compare);
            Changed?.Invoke();
        }

        public static int Compare(ItemInstance a, ItemInstance b)
        {
            int c = b.Grade.CompareTo(a.Grade);
            if (c == 0) c = a.SlotType.CompareTo(b.SlotType);
            if (c == 0) c = b.ItemLevel.CompareTo(a.ItemLevel);
            if (c == 0) c = b.Enhance.CompareTo(a.Enhance);
            if (c == 0) c = a.Uid.CompareTo(b.Uid);
            return c;
        }

        public void SetLocked(long uid, bool locked)
        {
            var item = Find(uid);
            if (item == null || item.Locked == locked) return;
            item.Locked = locked;
            Changed?.Invoke();
        }

        public int CountOf(string consumableId)
        {
            var s = Consumables.Find(c => c.Id == consumableId);
            return s != null ? s.Count : 0;
        }

        /// <summary>Adds up to the stack cap; returns how many were actually added.</summary>
        public int AddConsumable(string consumableId, int count)
        {
            if (string.IsNullOrEmpty(consumableId) || count <= 0) return 0;
            var s = Consumables.Find(c => c.Id == consumableId);
            if (s == null) Consumables.Add(s = new ConsumableStack { Id = consumableId });
            int added = Math.Min(count, ConsumableStack.MaxStack - s.Count);
            s.Count += added;
            if (added > 0) Changed?.Invoke();
            return added;
        }

        public bool TryTakeConsumable(string consumableId)
        {
            var s = Consumables.Find(c => c.Id == consumableId);
            if (s == null || s.Count <= 0) return false;
            s.Count--;
            if (s.Count == 0) Consumables.Remove(s);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Pays <paramref name="gold"/> if affordable.</summary>
        public bool TrySpendGold(long gold)
        {
            if (gold < 0 || Gold < gold) return false;
            Gold -= gold;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Pays 명예 for killing <paramref name="opponentId"/> in <paramref name="source"/> (see <see cref="Combat.HonorRules"/>).
        /// Returns the amount; 0 for a source that doesn't pay, without an opponent id or past the hourly limit.
        /// </summary>
        public int AwardHonor(Combat.HonorSource source, string opponentId, int opponentLevel, int myLevel, long nowUnix)
        {
            if (!Combat.HonorRules.Pays(source) || opponentId == null) return 0;
            // Entries older than the window go; so do ones far in the future (clock moved back).
            HonorLog.RemoveAll(a => a == null || Math.Abs(nowUnix - a.At) >= Combat.HonorRules.WindowSeconds);
            int paid = 0;
            foreach (var a in HonorLog)
                if (a.OpponentId == opponentId) paid++;
            if (paid >= Combat.HonorRules.MaxPaidPerOpponent) return 0;
            int reward = Combat.HonorRules.Reward(opponentLevel, myLevel);
            HonorLog.Add(new Combat.HonorAward { OpponentId = opponentId, At = nowUnix });
            Honor += reward;
            Changed?.Invoke();
            return reward;
        }

        /// <summary>Pays <paramref name="honor"/> 명예 if affordable.</summary>
        public bool TrySpendHonor(int honor)
        {
            if (honor < 0 || Honor < honor) return false;
            Honor -= honor;
            Changed?.Invoke();
            return true;
        }

        public void NotifyChanged() => Changed?.Invoke();
    }
}
