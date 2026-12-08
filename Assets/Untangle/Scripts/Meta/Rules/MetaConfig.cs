namespace Untangle.Meta
{
    /// Fixed rules from the Figma note "Shop, Quests, Achievements · Rules". Per-row values (rewards, targets) live in the sheet.
    public static class MetaConfig
    {
        public const int QuestsPerDay = 3;
        public const int ChestCoins = 100, ChestDiamonds = 5;
        public const int LoginDays = 7;
        public const int MaxTiers = 3;
        /// Free coins video: +FreeCoinsAmount each, no daily limit, a cooldown (seconds) between videos.
        public const int FreeCoinsAmount = 50, FreeCoinsCooldownSeconds = 180;
        public const int StarterOfferHours = 24;
        /// winsWithMovesLeft counts a win with at least this many moves left.
        public const int MovesLeftForBonus = 2;
    }

    /// The JSON data files: Assets/Untangle/Resources/<name>.json, written by Untangle > Meta > Import.
    /// Each matches one tab of the sheet.
    public static class MetaFiles
    {
        public const string Achievements = "Meta/achievements", Quests = "Meta/quests", Login = "Meta/login";
        public const string Folder = "Assets/Untangle/Resources/Meta";
        /// PlayerPrefs key of the meta save (MetaState as JSON). The game save uses its own key and is never touched.
        public const string SaveKey = "untangle.meta.v1";
        public static string Path(string name) => "Assets/Untangle/Resources/" + name + ".json";
    }
}
