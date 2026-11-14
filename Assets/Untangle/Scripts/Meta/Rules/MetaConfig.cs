namespace Untangle.Meta
{
    /// Fixed rules from the Figma note "Shop, Quests, Achievements · Rules". Per-row values (rewards, targets) live in the sheet.
    public static class MetaConfig
    {
        public const int QuestsPerDay = 3;
        public const int ChestCoins = 100, ChestDiamonds = 5;
        public const int LoginDays = 7;
        public const int MaxTiers = 3;
        public const int FreeCoinsPerDay = 3, FreeCoinsAmount = 50;
        public const int StarterOfferHours = 24;
        /// winsWithMovesLeft counts a win with at least this many moves left.
        public const int MovesLeftForBonus = 2;
    }
}
