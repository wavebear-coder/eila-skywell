using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    /// <summary>One 명예 상점 line: <see cref="Count"/> of a consumable for <see cref="Price"/> 명예.</summary>
    public sealed class HonorOffer
    {
        public readonly string ConsumableId;
        public readonly int Count;
        public readonly int Price;

        public HonorOffer(string consumableId, int count, int price)
        {
            ConsumableId = consumableId;
            Count = count;
            Price = price;
        }
    }

    /// <summary>
    /// 명예 상점: potions only (nothing that raises 전투력 for good). The list is data: edit it here. 2 · 1등급 stay
    /// 레이드 보상 전용. Prices are provisional.
    /// </summary>
    public static class HonorShop
    {
        public static readonly IReadOnlyList<HonorOffer> Offers = new[]
        {
            new HonorOffer(ConsumableCatalog.HpPotion, 20, 5),
            new HonorOffer(ConsumableCatalog.BuffId(ConsumableKind.Strength, 4), 1, 8),
            new HonorOffer(ConsumableCatalog.BuffId(ConsumableKind.Accuracy, 4), 1, 8),
            new HonorOffer(ConsumableCatalog.BuffId(ConsumableKind.Evasion, 4), 1, 8),
            new HonorOffer(ConsumableCatalog.BuffId(ConsumableKind.Defense, 4), 1, 8),
        };

        /// <summary>Buys an offer into <paramref name="bag"/>. Nothing is spent unless the whole bundle fits.</summary>
        public static bool TryBuy(Inventory bag, HonorOffer offer)
        {
            if (bag == null || offer == null || bag.CountOf(offer.ConsumableId) + offer.Count > ConsumableStack.MaxStack) return false;
            if (!bag.TrySpendHonor(offer.Price)) return false;
            bag.AddConsumable(offer.ConsumableId, offer.Count);
            return true;
        }
    }
}
