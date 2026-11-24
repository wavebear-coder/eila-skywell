using System;
using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;

namespace ProjectJ.Core.Cosmetics
{
    /// <summary>Tunables for 뽑기 · 합성 · 펫 성장 · 초월 (GDD §13).</summary>
    public static class CosmeticRules
    {
        /// <summary>뽑기 등급 확률 (%), index = grade 노말 … 신화. Shown in the shop (확률 공개).</summary>
        public static readonly float[] GachaRates = { 64.948f, 20f, 14f, 1f, 0.05f, 0.002f };

        /// <summary>합성: this many of one kind and grade go in…</summary>
        public const int MergeCount = 4;
        /// <summary>…and come out one grade higher with this chance (index = input grade), else a random look of the same grade.</summary>
        public static readonly float[] MergeSuccess = { 0.3f, 0.15f, 0.11f, 0.1f, 0.05f };
        /// <summary>
        /// 합성 천장 (index = input grade, 0 = none): after this many failures in a row for one kind and grade, the next
        /// 합성 always succeeds (고급→영웅 15, 영웅→전설 10, 전설→신화 8).
        /// </summary>
        public static readonly int[] MergePity = { 0, 0, 15, 10, 8 };

        public const int PetMaxLevel = 30;
        /// <summary>Pet EXP from level <paramref name="level"/> to the next (from 펫 경험치 아이템 — kills give pets nothing).</summary>
        public static int PetExpToNext(int level) => 300 * Math.Max(1, level);
        /// <summary>
        /// Share of the Lv.30 (MAX) value a pet's 기본 options have at <paramref name="level"/>: +5% of the Lv.1 value per
        /// level, Lv.1 = 1 / 2.45 ≈ 41%, Lv.30 = 100%.
        /// </summary>
        public static float PetStatScale(int level) =>
            (1f + 0.05f * (Math.Max(1, Math.Min(PetMaxLevel, level)) - 1)) / (1f + 0.05f * (PetMaxLevel - 1));
        /// <summary>A pet's level-scaled 기본 options (the first lines); 심화 · 특화 after them are fixed by grade.</summary>
        public const int PetBaseLines = 2;

        /// <summary>샘결정 (유료 재화) per draw.</summary>
        public const int TicketPrice = 200;
        /// <summary>10+1 묶음: 2,000 샘결정에 11회.</summary>
        public const int BundleCount = 10, BundleBonus = 1;
        /// <summary>11 = the 10+1 bundle.</summary>
        public const int BundleDraws = BundleCount + BundleBonus;
        /// <summary>테스트 충전 amount (real payments come with the online build).</summary>
        public const int TestChargeAmount = 10000;
        /// <summary>뽑기권 per banner from a rewarded raid clear.</summary>
        public const int RaidTicketReward = 1;

        public static int TicketCost(int count) => count == BundleCount + BundleBonus ? BundleCount * TicketPrice : count * TicketPrice;
    }

    /// <summary>One owned costume / mount / pet. Pets carry their own level and EXP.</summary>
    [Serializable]
    public sealed class CosmeticInstance
    {
        public long Uid;
        public string DefId = "";
        public int Level = 1;
        public int Exp;

        public CosmeticDef Def => CosmeticCatalog.Find(DefId);
        public bool IsMaxLevel => Level >= CosmeticRules.PetMaxLevel;
    }

    public struct MergeResult
    {
        public bool Done;
        public bool Upgraded;
        /// <summary>This success came from the 천장.</summary>
        public bool Pity;
        public CosmeticInstance Result;
        public string Error;
    }

    /// <summary>
    /// 외형 보관함 (account-wide, saved): owned costumes / mounts / pets, what is worn, 샘결정 and 뽑기권.
    /// Equipped looks apply to every class.
    /// </summary>
    [Serializable]
    public sealed class CosmeticCollection
    {
        public List<CosmeticInstance> Owned = new List<CosmeticInstance>();
        public long LastUid;
        /// <summary>Equipped uids (0 = none), one per <see cref="CosmeticKind"/>.</summary>
        public long WeaponCostume, BodyCostume, Mount, Pet;
        /// <summary>샘결정 (유료 재화).</summary>
        public int Crystals;
        public int CostumeTickets, MountTickets, PetTickets;
        /// <summary>합성 failures in a row, index = kind × <see cref="CosmeticCatalog.GradeCount"/> + input grade (천장).</summary>
        public int[] MergeFails = new int[0];

        [NonSerialized] private Action _changed;
        /// <summary>Raised after any change (owned, worn, currency, pet level).</summary>
        public event Action Changed
        {
            add => _changed += value;
            remove => _changed -= value;
        }

        public void NotifyChanged() => _changed?.Invoke();

        // ---------------- owned ----------------

        public CosmeticInstance Add(string defId, bool notify = true)
        {
            if (CosmeticCatalog.Find(defId) == null) return null;
            var inst = new CosmeticInstance { Uid = ++LastUid, DefId = defId };
            Owned.Add(inst);
            if (notify) NotifyChanged();
            return inst;
        }

        public CosmeticInstance Find(long uid) => uid == 0 ? null : Owned.Find(i => i.Uid == uid);

        public int CountOf(string defId) => Owned.FindAll(i => i.DefId == defId).Count;

        public List<CosmeticInstance> OwnedOf(CosmeticKind kind) => Owned.FindAll(i => i.Def != null && i.Def.Kind == kind);

        /// <summary>Drops entries whose template vanished and worn uids that point at nothing (old / edited saves).</summary>
        public void Sanitize()
        {
            if (Owned == null) Owned = new List<CosmeticInstance>();
            foreach (var i in Owned) if (i != null) LastUid = Math.Max(LastUid, i.Uid); // never reuse a uid
            Owned.RemoveAll(i => i == null || CosmeticCatalog.Find(i.DefId) == null);
            foreach (var i in Owned) i.Level = Math.Max(1, Math.Min(CosmeticRules.PetMaxLevel, i.Level));
            foreach (CosmeticKind k in Enum.GetValues(typeof(CosmeticKind)))
            {
                var worn = Find(EquippedUid(k));
                if (worn == null || worn.Def.Kind != k) SetSlot(k, 0);
            }
        }

        // ---------------- worn ----------------

        public long EquippedUid(CosmeticKind kind)
        {
            switch (kind)
            {
                case CosmeticKind.WeaponCostume: return WeaponCostume;
                case CosmeticKind.BodyCostume: return BodyCostume;
                case CosmeticKind.Mount: return Mount;
                default: return Pet;
            }
        }

        private void SetSlot(CosmeticKind kind, long uid)
        {
            switch (kind)
            {
                case CosmeticKind.WeaponCostume: WeaponCostume = uid; break;
                case CosmeticKind.BodyCostume: BodyCostume = uid; break;
                case CosmeticKind.Mount: Mount = uid; break;
                default: Pet = uid; break;
            }
        }

        public CosmeticInstance Equipped(CosmeticKind kind) => Find(EquippedUid(kind));

        public bool IsEquipped(long uid)
        {
            if (uid == 0) return false;
            return WeaponCostume == uid || BodyCostume == uid || Mount == uid || Pet == uid;
        }

        public bool Equip(long uid)
        {
            var inst = Find(uid);
            if (inst?.Def == null) return false;
            SetSlot(inst.Def.Kind, uid);
            NotifyChanged();
            return true;
        }

        public void Unequip(CosmeticKind kind)
        {
            if (EquippedUid(kind) == 0) return;
            SetSlot(kind, 0);
            NotifyChanged();
        }

        /// <summary>Stats of everything worn (pets' 기본 options scaled by level). The mount's speed is separate: <see cref="MountSpeed"/>.</summary>
        public void AddBonusTo(ref StatBonus bonus)
        {
            foreach (CosmeticKind k in Enum.GetValues(typeof(CosmeticKind)))
            {
                var inst = Equipped(k);
                var def = inst?.Def;
                if (def == null) continue;
                foreach (var line in StatsOf(inst)) bonus.Add(line.Stat, line.Value);
            }
        }

        public static List<StatLine> StatsOf(CosmeticInstance inst)
        {
            var list = new List<StatLine>();
            var def = inst?.Def;
            if (def == null) return list;
            float scale = def.IsPet ? CosmeticRules.PetStatScale(inst.Level) : 1f;
            for (int i = 0; i < def.Stats.Length; i++)
            {
                var line = def.Stats[i];
                bool scaled = def.IsPet && i < CosmeticRules.PetBaseLines;
                list.Add(new StatLine(line.Stat, scaled ? line.Value * scale : line.Value));
            }
            return list;
        }

        /// <summary>Worn mount's riding speed bonus (0.2 = +20%), 0 without a mount.</summary>
        public float MountSpeed => Equipped(CosmeticKind.Mount)?.Def?.MountSpeed ?? 0f;

        public bool HasMount => Equipped(CosmeticKind.Mount) != null;

        // ---------------- pets ----------------

        /// <summary>펫 경험치 아이템 owned: 소, 중, 대 (펫 경험치 던전 rewards).</summary>
        public int[] PetExpItems = new int[3];

        public int PetExpItemCount(PetExpItem item) => PetExpItems != null && PetExpItems.Length > (int)item ? PetExpItems[(int)item] : 0;

        public void AddPetExpItems(PetExpItem item, int count)
        {
            if (PetExpItems == null || PetExpItems.Length < 3) PetExpItems = new int[3];
            PetExpItems[(int)item] = Math.Max(0, PetExpItems[(int)item] + count);
            NotifyChanged();
        }

        /// <summary>
        /// Feeds up to <paramref name="count"/> items to the worn pet, one by one, stopping when it reaches max level
        /// (no item is wasted on a max pet). Returns how many were used; <paramref name="levels"/> = levels gained.
        /// </summary>
        public int UsePetExpItems(PetExpItem item, int count, out int levels)
        {
            levels = 0;
            var pet = Equipped(CosmeticKind.Pet);
            int used = 0;
            while (used < count && pet != null && !pet.IsMaxLevel && PetExpItemCount(item) > 0)
            {
                PetExpItems[(int)item]--;
                levels += GainPetExp(PetDungeonRules.ExpOf(item));
                used++;
            }
            if (used > 0) NotifyChanged();
            return used;
        }

        /// <summary>Gives the worn pet EXP. Returns the levels it gained.</summary>
        public int GainPetExp(int amount)
        {
            var pet = Equipped(CosmeticKind.Pet);
            if (pet == null || amount <= 0 || pet.IsMaxLevel) return 0;
            int gained = 0;
            pet.Exp += amount;
            while (!pet.IsMaxLevel && pet.Exp >= CosmeticRules.PetExpToNext(pet.Level))
            {
                pet.Exp -= CosmeticRules.PetExpToNext(pet.Level);
                pet.Level++;
                gained++;
            }
            if (pet.IsMaxLevel) pet.Exp = 0;
            NotifyChanged();
            return gained;
        }

        /// <summary>
        /// 초월 재료: another copy of the same pet (same species and grade), not worn. Lowest level first, so the
        /// best-raised spare is kept. Null when there is none.
        /// </summary>
        public CosmeticInstance TranscendPartner(long uid)
        {
            var main = Find(uid);
            if (main?.Def == null || !main.Def.IsPet) return null;
            CosmeticInstance best = null;
            foreach (var i in Owned)
            {
                if (i == main || i.DefId != main.DefId || IsEquipped(i.Uid)) continue;
                if (best == null || i.Level < best.Level) best = i;
            }
            return best;
        }

        /// <summary>Why 초월 is not possible right now (null = possible).</summary>
        public string TranscendBlocker(long uid)
        {
            var main = Find(uid);
            var def = main?.Def;
            if (def == null || !def.IsPet) return "펫이 아닙니다.";
            if (def.Grade >= ItemGrade.Mythic) return "신화 펫은 더 초월할 수 없습니다.";
            if (!main.IsMaxLevel) return $"Lv.{CosmeticRules.PetMaxLevel}까지 키워야 합니다.";
            if (TranscendPartner(uid) == null) return $"같은 펫({ItemGrades.DisplayName(def.Grade)} {def.Name})이 하나 더 필요합니다.";
            return null;
        }

        /// <summary>
        /// 초월: a max-level pet plus a second copy of the same pet become that species one grade up (Lv.1).
        /// The new pet takes the original's place if it was worn.
        /// </summary>
        public CosmeticInstance Transcend(long uid)
        {
            if (TranscendBlocker(uid) != null) return null;
            var main = Find(uid);
            var partner = TranscendPartner(uid);
            var next = CosmeticCatalog.PetOf(main.Def.Species, main.Def.Grade + 1);
            if (next == null) return null;
            bool worn = Pet == main.Uid;
            Owned.Remove(main);
            Owned.Remove(partner);
            var result = Add(next.Id, notify: false);
            if (worn) Pet = result.Uid;
            NotifyChanged();
            return result;
        }

        // ---------------- 합성 (costumes · mounts) ----------------

        /// <summary>
        /// Looks 합성 would use for <paramref name="kind"/> at <paramref name="grade"/>: never worn ones, spare copies first
        /// (so one of each look is kept as long as possible).
        /// </summary>
        public List<CosmeticInstance> MergeCandidates(CosmeticKind kind, ItemGrade grade)
        {
            var list = Owned.FindAll(i => i.Def != null && i.Def.Kind == kind && i.Def.Grade == grade && !IsEquipped(i.Uid));
            var seen = new Dictionary<string, int>();
            foreach (var i in Owned) if (IsEquipped(i.Uid)) seen[i.DefId] = 1; // the worn copy is the one kept
            var spares = new List<CosmeticInstance>();
            var firsts = new List<CosmeticInstance>();
            foreach (var i in list)
            {
                seen.TryGetValue(i.DefId, out int n);
                if (n > 0) spares.Add(i);
                else firsts.Add(i);
                seen[i.DefId] = n + 1;
            }
            spares.AddRange(firsts);
            return spares;
        }

        public static bool CanMergeKind(CosmeticKind kind) => kind != CosmeticKind.Pet;

        /// <summary>
        /// 합성: <see cref="CosmeticRules.MergeCount"/> looks of one kind and grade → one look a grade higher
        /// (<see cref="CosmeticRules.MergeSuccess"/>), otherwise a random look of the same grade.
        /// </summary>
        public MergeResult Merge(CosmeticKind kind, ItemGrade grade, IRandomSource random)
        {
            if (!CanMergeKind(kind)) return new MergeResult { Error = "펫은 합성 대신 초월을 사용합니다." };
            if (grade >= ItemGrade.Mythic) return new MergeResult { Error = "신화 등급은 합성할 수 없습니다." };
            var inputs = MergeCandidates(kind, grade);
            if (inputs.Count < CosmeticRules.MergeCount)
                return new MergeResult { Error = $"장착하지 않은 {ItemGrades.DisplayName(grade)} {CosmeticCatalog.KindName(kind)}이(가) {CosmeticRules.MergeCount}개 필요합니다." };
            for (int n = 0; n < CosmeticRules.MergeCount; n++) Owned.Remove(inputs[n]);
            bool pity = MergePityReady(kind, grade);
            bool up = pity || random.NextFloat() < CosmeticRules.MergeSuccess[(int)grade];
            SetMergeFails(kind, grade, up ? 0 : MergeFailCount(kind, grade) + 1);
            var pool = CosmeticCatalog.Of(kind, up ? grade + 1 : grade);
            var pick = pool[Math.Min(pool.Count - 1, (int)(random.NextFloat() * pool.Count))];
            var result = Add(pick.Id, notify: false);
            NotifyChanged();
            return new MergeResult { Done = true, Upgraded = up, Pity = pity, Result = result };
        }

        /// <summary>합성 failures in a row for <paramref name="kind"/> at <paramref name="grade"/>.</summary>
        public int MergeFailCount(CosmeticKind kind, ItemGrade grade)
        {
            int i = (int)kind * CosmeticCatalog.GradeCount + (int)grade;
            return MergeFails != null && i < MergeFails.Length ? MergeFails[i] : 0;
        }

        /// <summary>True when the next 합성 of this kind and grade is guaranteed (천장 reached).</summary>
        public bool MergePityReady(CosmeticKind kind, ItemGrade grade)
        {
            int g = (int)grade;
            int pity = g < CosmeticRules.MergePity.Length ? CosmeticRules.MergePity[g] : 0;
            return pity > 0 && MergeFailCount(kind, grade) >= pity;
        }

        private void SetMergeFails(CosmeticKind kind, ItemGrade grade, int value)
        {
            int size = Enum.GetValues(typeof(CosmeticKind)).Length * CosmeticCatalog.GradeCount;
            if (MergeFails == null || MergeFails.Length < size) Array.Resize(ref MergeFails, size);
            MergeFails[(int)kind * CosmeticCatalog.GradeCount + (int)grade] = Math.Max(0, value);
        }

        // ---------------- 재화 · 뽑기권 ----------------

        public int Tickets(GachaBanner banner)
        {
            switch (banner)
            {
                case GachaBanner.Costume: return CostumeTickets;
                case GachaBanner.Mount: return MountTickets;
                default: return PetTickets;
            }
        }

        public void AddTickets(GachaBanner banner, int count)
        {
            switch (banner)
            {
                case GachaBanner.Costume: CostumeTickets = Math.Max(0, CostumeTickets + count); break;
                case GachaBanner.Mount: MountTickets = Math.Max(0, MountTickets + count); break;
                default: PetTickets = Math.Max(0, PetTickets + count); break;
            }
            NotifyChanged();
        }


        public void AddCrystals(int amount)
        {
            Crystals = Math.Max(0, Crystals + amount);
            NotifyChanged();
        }
    }

    /// <summary>뽑기: one 뽑기권 per draw; grade by <see cref="CosmeticRules.GachaRates"/>, then a random look of that grade.</summary>
    public static class Gacha
    {
        public static ItemGrade RollGrade(IRandomSource random)
        {
            float roll = random.NextFloat() * 100f;
            float acc = 0f;
            for (int g = 0; g < CosmeticRules.GachaRates.Length; g++)
            {
                acc += CosmeticRules.GachaRates[g];
                if (roll < acc) return (ItemGrade)g;
            }
            return ItemGrade.Normal;
        }

        /// <summary>
        /// How <paramref name="count"/> draws are paid: 뽑기권 (raid rewards) when there are enough for all of them, otherwise
        /// 샘결정 (<see cref="CosmeticRules.TicketCost"/>: 200 each, 2,000 for 10+1).
        /// </summary>
        public static bool UsesTickets(CosmeticCollection collection, GachaBanner banner, int count) =>
            collection != null && count > 0 && collection.Tickets(banner) >= count;

        public static bool CanDraw(CosmeticCollection collection, GachaBanner banner, int count) =>
            collection != null && count > 0 && (UsesTickets(collection, banner, count) || collection.Crystals >= CosmeticRules.TicketCost(count));

        /// <summary>Draws <paramref name="count"/> times straight from 샘결정 (or 뽑기권). Null (nothing spent) when short.</summary>
        public static List<CosmeticInstance> Draw(CosmeticCollection collection, GachaBanner banner, int count, IRandomSource random)
        {
            if (!CanDraw(collection, banner, count)) return null;
            bool tickets = UsesTickets(collection, banner, count);
            var results = new List<CosmeticInstance>(count);
            for (int n = 0; n < count; n++)
            {
                var pool = CosmeticCatalog.Pool(banner, RollGrade(random));
                var def = pool[Math.Min(pool.Count - 1, (int)(random.NextFloat() * pool.Count))];
                results.Add(collection.Add(def.Id, notify: false));
            }
            if (tickets) collection.AddTickets(banner, -count); // notifies once
            else collection.AddCrystals(-CosmeticRules.TicketCost(count));
            return results;
        }
    }
}
