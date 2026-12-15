using System.Collections.Generic;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>A paid teleport target (텔레포터).</summary>
    public readonly struct TeleportDestination
    {
        public readonly string Name;
        public readonly Vector3 Position;
        public readonly int Price;
        public readonly int RecommendedLevel;

        public TeleportDestination(string name, Vector3 position, int price, int recommendedLevel)
        {
            Name = name;
            Position = position;
            Price = price;
            RecommendedLevel = recommendedLevel;
        }
    }

    /// <summary>
    /// Town NPC transactions: buying potions and skill books, storage moves and teleporting.
    /// Every method returns a Korean message for the HUD toast and whether it succeeded.
    /// </summary>
    public static class TownServices
    {
        /// <summary>즉시 이동: gold per metre of straight-line distance.</summary>
        public const int GoldPerMeter = 1;

        /// <summary>즉시 이동 price for <paramref name="distance"/> metres (at least 1 gold).</summary>
        public static int InstantTravelCost(float distance) => Mathf.Max(1, Mathf.CeilToInt(distance * GoldPerMeter));

        /// <summary>
        /// 구역별 잡화상: the best buff potion grade sold in a town of <paramref name="zone"/> (0-based) — 1구역 5등급,
        /// 2·3구역 4등급, 4구역부터 (later zones too) 3등급. Lower grades are always sold too.
        /// </summary>
        public static int ShopBestGradeOfZone(int zone) => zone <= 0 ? 5 : zone <= 2 ? 4 : ConsumableCatalog.ShopBestGrade;

        /// <summary>Best buff grade of the 잡화상 the player uses (nearest town; the single test town sells up to 3등급).</summary>
        public static int ShopBestGrade(PrototypeBootstrap boot)
        {
            if (boot == null || !boot.UseWorldTowns) return ConsumableCatalog.ShopBestGrade;
            var town = boot.Town;
            return town != null ? ShopBestGradeOfZone(HuntingGrounds.ZoneAt(town.Center)) : ConsumableCatalog.ShopBestGrade;
        }

        /// <summary>Skill book price by unlock level (Lv.5 1,000 · 10 2,000 · 15 5,000 · 20 10,000 · 40 50,000 · 60 500,000 · 70 10,000,000).</summary>
        public static int SkillBookPrice(SkillData skill) =>
            skill == null || skill.UnlockLevel <= 1 ? 0 : skill.UnlockLevel <= 5 ? 1000 : skill.UnlockLevel <= 10 ? 2000
            : skill.UnlockLevel <= 15 ? 5000 : skill.UnlockLevel <= 20 ? 10000 : skill.UnlockLevel <= 40 ? 50000
            : skill.UnlockLevel <= 60 ? 500000 : 10000000;

        /// <summary>순례 단련: buys the next 단계 for the current character.</summary>
        public static bool BuyTraining(PrototypeBootstrap boot, out string message)
        {
            var player = PrototypeBootstrap.Player;
            var progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            if (boot == null || progression == null)
            {
                message = "단련할 수 없습니다";
                return false;
            }
            int next = progression.Progress.Training + 1;
            var result = progression.Train(boot.Bag);
            switch (result)
            {
                case Core.Growth.TrainResult.Trained:
                    message = $"순례 단련 {next}단계 (-{Core.Growth.PilgrimTraining.PriceOf(next):N0} 골드)";
                    return true;
                case Core.Growth.TrainResult.MaxReached:
                    message = "단련이 최대 단계입니다";
                    return false;
                case Core.Growth.TrainResult.LevelTooLow:
                    message = $"Lv.{Core.Growth.PilgrimTraining.RequiredLevel(next)}부터 단련할 수 있습니다";
                    return false;
                default:
                    message = $"골드가 부족합니다 ({Core.Growth.PilgrimTraining.PriceOf(next):N0} 필요)";
                    return false;
            }
        }

        /// <summary>펫 경험치 결정 구매 (하루 5개, 계정 합산).</summary>
        public static bool BuyPetExp(PrototypeBootstrap boot, Core.Cosmetics.PetExpItem item, out string message)
        {
            if (boot == null || boot.PetSale == null)
            {
                message = "구매할 수 없습니다";
                return false;
            }
            int price = Core.Cosmetics.PetExpSaleRules.PriceOf(item);
            switch (Core.Cosmetics.PetExpSaleRules.TryBuy(boot.Bag, boot.Cosmetics, boot.PetSale, item))
            {
                case Core.Cosmetics.PetSaleResult.Ok:
                    message = $"{Core.Cosmetics.PetDungeonRules.NameOf(item)} 구매 (-{price:N0} 골드)";
                    return true;
                case Core.Cosmetics.PetSaleResult.DailyLimit:
                    message = $"오늘은 더 살 수 없습니다 (하루 {Core.Cosmetics.PetExpSaleRules.DailyLimit}개)";
                    return false;
                default:
                    message = $"골드가 부족합니다 ({price:N0} 필요)";
                    return false;
            }
        }

        public static bool BuyConsumable(PrototypeBootstrap boot, string id, int count, out string message)
        {
            var def = ConsumableCatalog.Find(id);
            if (boot == null || def == null || count <= 0)
            {
                message = "구매할 수 없습니다";
                return false;
            }
            if (!def.SoldInShop)
            {
                message = "상점에서 판매하지 않는 물약입니다";
                return false;
            }
            int best = ShopBestGrade(boot);
            if (def.IsBuff && def.Grade < best)
            {
                message = $"이 마을 잡화상은 {best}등급 물약까지만 팝니다";
                return false;
            }
            var bag = boot.Bag;
            count = Mathf.Min(count, ConsumableStack.MaxStack - bag.CountOf(id));
            if (count <= 0)
            {
                message = $"{def.Name}은(는) 더 가질 수 없습니다 (최대 {ConsumableStack.MaxStack})";
                return false;
            }
            int total = def.Price * count;
            if (!bag.TrySpendGold(total))
            {
                message = $"골드가 부족합니다 ({total:N0} 필요)";
                return false;
            }
            bag.AddConsumable(id, count);
            message = $"{def.Name} ×{count} 구매 (-{total:N0} 골드)";
            return true;
        }

        /// <summary>
        /// 자동 보급 at the 잡화상: sells bag equipment of <see cref="GameSettings.AutoSellGrade"/> or lower (never locked, worn or
        /// better-than-worn ▲ items), then buys HP 물약 up to <see cref="GameSettings.AutoSupplyPotions"/> as far as gold allows.
        /// Returns the summary line ("" when nothing happened).
        /// </summary>
        public static string Supply(PrototypeBootstrap boot, PlayerProgression progression)
        {
            if (boot == null) return "";
            var bag = boot.Bag;
            var parts = new System.Collections.Generic.List<string>();
            int sellGrade = GameSettings.AutoSellGrade;
            if (sellGrade >= 0)
            {
                var grades = new bool[System.Enum.GetValues(typeof(ItemGrade)).Length];
                for (int g = 0; g <= sellGrade; g++) grades[g] = true;
                var (count, gold) = bag.SellAll(grades, item => GearBalance.UpgradeGain(progression, item, out _) >= GearBalance.MinUpgradeGain);
                if (count > 0) parts.Add($"{count}개 판매 +{gold:N0}골드");
            }
            var hp = ConsumableCatalog.Find(ConsumableCatalog.HpPotion);
            int need = GameSettings.AutoSupplyPotions - bag.CountOf(ConsumableCatalog.HpPotion);
            if (hp != null && need > 0)
            {
                int afford = hp.Price > 0 ? (int)System.Math.Min(need, bag.Gold / hp.Price) : need;
                int buy = Mathf.Min(need, afford);
                if (buy > 0 && BuyConsumable(boot, hp.Id, buy, out _)) parts.Add($"HP 물약 {buy}개 구매 -{buy * hp.Price:N0}골드");
                if (buy < need) parts.Add("<color=#FF8C78>골드 부족</color>");
            }
            return parts.Count > 0 ? "보급: " + string.Join(" · ", parts) : "";
        }

        /// <summary>Teaches <paramref name="skill"/> to <paramref name="classId"/> (any class, learned per class).</summary>
        public static bool BuySkillBook(PrototypeBootstrap boot, ClassId classId, SkillData skill, out string message)
        {
            if (boot == null || skill == null || skill.UnlockLevel <= 1 || skill.IsAwakening)
            {
                message = "구매할 수 없습니다";
                return false;
            }
            var progress = boot.ProgressOf(classId);
            if (progress.Knows(skill.Id))
            {
                message = "이미 익힌 스킬입니다";
                return false;
            }
            int price = SkillBookPrice(skill);
            if (!boot.Bag.TrySpendGold(price))
            {
                message = $"골드가 부족합니다 ({price:N0} 필요)";
                return false;
            }
            // The live character (if it's this class) refreshes its skill buttons through progression.
            var live = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            if (live != null && live.Class != null && live.Class.Id == classId) live.Learn(skill);
            else progress.Learn(skill.Id);
            boot.MarkDirty();
            string cls = boot.FindClass(classId)?.DisplayName ?? classId.ToString();
            message = progress.Level >= skill.UnlockLevel
                ? $"[{cls}] {skill.DisplayName} 습득!"
                : $"[{cls}] {skill.DisplayName} 습득 — Lv.{skill.UnlockLevel}부터 사용 가능";
            return true;
        }

        public static bool Deposit(PrototypeBootstrap boot, long uid, out string message)
        {
            bool ok = boot != null && boot.Storage.Deposit(boot.Bag, uid);
            if (ok) boot.MarkDirty();
            message = ok ? "창고에 맡겼습니다" : boot != null && boot.Storage.IsFull ? "창고가 가득 찼습니다" : "맡길 수 없습니다";
            return ok;
        }

        /// <summary>
        /// 자동 보관 at the 창고지기: moves every bag item to storage except locked ones (kept on purpose) and those better than
        /// what the character wears (▲ — to equip). Stops when storage is full. Returns how many moved.
        /// </summary>
        public static int StoreAll(PrototypeBootstrap boot, PlayerProgression progression)
        {
            if (boot == null) return 0;
            int moved = 0;
            foreach (var item in boot.Bag.Items.ToArray())
            {
                if (boot.Storage.IsFull) break;
                if (item.Locked || GearBalance.UpgradeGain(progression, item, out _) >= GearBalance.MinUpgradeGain) continue;
                if (boot.Storage.Deposit(boot.Bag, item.Uid)) moved++;
            }
            if (moved > 0) boot.MarkDirty();
            return moved;
        }

        public static bool Withdraw(PrototypeBootstrap boot, long uid, out string message)
        {
            bool ok = boot != null && boot.Storage.Withdraw(boot.Bag, uid);
            if (ok) boot.MarkDirty();
            message = ok ? "가방으로 꺼냈습니다" : boot != null && boot.Bag.IsFull ? "가방이 가득 찼습니다" : "꺼낼 수 없습니다";
            return ok;
        }

        /// <summary>맡기기 (several): moves the chosen bag items to storage in bag order, until storage is full. Returns how many moved.</summary>
        public static int DepositMany(PrototypeBootstrap boot, ICollection<long> uids, out string message)
        {
            int moved = 0;
            if (boot != null && uids != null)
                foreach (var item in boot.Bag.Items.ToArray())
                    if (uids.Contains(item.Uid) && boot.Storage.Deposit(boot.Bag, item.Uid)) moved++;
            if (moved > 0) boot.MarkDirty();
            int left = (uids?.Count ?? 0) - moved;
            message = moved == 0 ? (boot != null && boot.Storage.IsFull ? "창고가 가득 찼습니다" : "맡길 장비를 가방에서 고르세요")
                : left > 0 ? $"{moved}개 맡겼습니다 · 창고가 가득 차 {left}개는 가방에 남았습니다" : $"{moved}개를 창고에 맡겼습니다";
            return moved;
        }

        /// <summary>찾기 (several): moves the chosen storage items to the bag in storage order, until the bag is full. Returns how many moved.</summary>
        public static int WithdrawMany(PrototypeBootstrap boot, ICollection<long> uids, out string message)
        {
            int moved = 0;
            if (boot != null && uids != null)
                foreach (var item in boot.Storage.Items.ToArray())
                    if (uids.Contains(item.Uid) && boot.Storage.Withdraw(boot.Bag, item.Uid)) moved++;
            if (moved > 0) boot.MarkDirty();
            int left = (uids?.Count ?? 0) - moved;
            message = moved == 0 ? (boot != null && boot.Bag.IsFull ? "가방이 가득 찼습니다" : "찾을 장비를 창고에서 고르세요")
                : left > 0 ? $"{moved}개 찾았습니다 · 가방이 가득 차 {left}개는 창고에 남았습니다" : $"{moved}개를 가방으로 찾았습니다";
            return moved;
        }

        public static bool Teleport(PrototypeBootstrap boot, TeleportDestination to, out string message)
        {
            var player = PrototypeBootstrap.Player;
            if (boot == null || player == null || player.Self.IsDead || boot.InInstance)
            {
                message = "지금은 이동할 수 없습니다";
                return false;
            }
            if (!boot.Bag.TrySpendGold(to.Price))
            {
                message = $"골드가 부족합니다 ({to.Price:N0} 필요)";
                return false;
            }
            player.CancelRecall();
            player.Teleport(to.Position);
            var cam = Camera.main != null ? Camera.main.GetComponent<QuarterViewCamera>() : null;
            if (cam != null) cam.SnapToTarget();
            message = $"{to.Name}(으)로 이동했습니다";
            return true;
        }
    }
}
