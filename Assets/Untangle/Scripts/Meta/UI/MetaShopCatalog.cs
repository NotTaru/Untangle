namespace Untangle.Meta
{
    /// Shop prices and contents from the Figma note "Shop, Quests, Achievements · Rules" (31 · Shop).
    /// Real-money items are placeholders: they grant at once until Unity IAP (M4).
    public static class MetaShopCatalog
    {
        // Starter Pack: $2.99 once (shown with $9.99 struck through, -70%): 1,000 coins, 100 diamonds, Hint ×3, no ads
        public const string StarterPrice = "$2.99", StarterWasPrice = "$9.99", StarterBadge = "-70%";
        public static readonly Reward[] Starter =
        {
            new Reward(RewardType.Coins, 1000), new Reward(RewardType.Diamonds, 100), new Reward(RewardType.Hint, 3),
        };

        public const string RemoveAdsPrice = "$3.99";

        public struct ToolPack
        {
            public string tool, label;
            public int count, price;
            public bool diamonds;
        }

        public static readonly ToolPack[] Tools =
        {
            new ToolPack { tool = RewardType.Undo, label = "Undo", count = 5, price = 90 },
            new ToolPack { tool = RewardType.Hint, label = "Hint", count = 3, price = 135 },
            new ToolPack { tool = RewardType.Eraser, label = "Eraser", count = 3, price = 40, diamonds = true },
        };

        // Tool box: 5 of each for 65 diamonds
        public const int ToolBoxEach = 5, ToolBoxPrice = 65;
        public const string ToolBoxTag = "SAVE 25%";

        public struct CoinPack
        {
            public int coins, diamondPrice;
            public string tag;
            public bool best;
        }

        public static readonly CoinPack[] Coins =
        {
            new CoinPack { coins = 500, diamondPrice = 20 },
            new CoinPack { coins = 1200, diamondPrice = 45, tag = "+20%" },
            new CoinPack { coins = 3000, diamondPrice = 100, tag = "BEST VALUE", best = true },
        };

        // Diamonds: same packs as 19 · Get diamonds (Economy.DiamondPacks in the game)
    }
}
