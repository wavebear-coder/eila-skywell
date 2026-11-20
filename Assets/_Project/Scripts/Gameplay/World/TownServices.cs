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
        /// <summary>Skill book price by the skill's unlock level (Lv.3 → 150, Lv.5 → 500).</summary>
        public static int SkillBookPrice(SkillData skill) =>
            skill == null || skill.UnlockLevel <= 1 ? 0 : skill.UnlockLevel <= 3 ? 150 : skill.UnlockLevel <= 5 ? 500 : 200 * skill.UnlockLevel;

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

        /// <summary>Teaches <paramref name="skill"/> to <paramref name="classId"/> (any class, learned per class).</summary>
        public static bool BuySkillBook(PrototypeBootstrap boot, ClassId classId, SkillData skill, out string message)
        {
            if (boot == null || skill == null || skill.UnlockLevel <= 1)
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

        public static bool Withdraw(PrototypeBootstrap boot, long uid, out string message)
        {
            bool ok = boot != null && boot.Storage.Withdraw(boot.Bag, uid);
            if (ok) boot.MarkDirty();
            message = ok ? "가방으로 꺼냈습니다" : boot != null && boot.Bag.IsFull ? "가방이 가득 찼습니다" : "꺼낼 수 없습니다";
            return ok;
        }

        public static bool Teleport(PrototypeBootstrap boot, TeleportDestination to, out string message)
        {
            var player = PrototypeBootstrap.Player;
            if (boot == null || player == null || player.Self.IsDead || (boot.Raid != null && boot.Raid.IsActive))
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
