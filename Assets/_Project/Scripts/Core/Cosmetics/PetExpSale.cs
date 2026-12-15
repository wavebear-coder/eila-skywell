using ProjectJ.Core.Items;

namespace ProjectJ.Core.Cosmetics
{
    public enum PetSaleResult
    {
        Ok,
        DailyLimit,
        NotEnoughGold,
    }

    /// <summary>
    /// 펫 경험치 결정 골드 판매 (골드 소비처 D): 잡화상 sells 소 · 중 · 대 for 골드, 5 per day for the whole account
    /// (<see cref="DailyLockout"/>, resets at local midnight; shared with every character).
    /// </summary>
    public static class PetExpSaleRules
    {
        public const int DailyLimit = 5;

        private static readonly int[] Prices = { 200_000, 600_000, 1_600_000 };

        public static int PriceOf(PetExpItem item) => Prices[(int)item];

        /// <summary>Pays and delivers one crystal. Nothing changes on failure.</summary>
        public static PetSaleResult TryBuy(Inventory bag, CosmeticCollection wallet, DailyLockout limit, PetExpItem item)
        {
            if (limit.Remaining <= 0) return PetSaleResult.DailyLimit;
            if (!bag.TrySpendGold(PriceOf(item))) return PetSaleResult.NotEnoughGold;
            limit.TryConsume();
            wallet.AddPetExpItems(item, 1);
            return PetSaleResult.Ok;
        }
    }
}
