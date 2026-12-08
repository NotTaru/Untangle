using System;
using System.Collections.Generic;
using System.Linq;

namespace Untangle.Meta
{
    // Rows of the Google Sheet "Final Project" (tabs Achievements, Quests, Login). Field names = column headers,
    // so a sheet row, a CSV row and a JSON object are the same thing. The JSON files wrap them as { "rows": [ ... ] }.

    [Serializable]
    public class AchievementRow
    {
        public string id, title, desc, icon, stat, rewardType;
        public int tier, target, rewardAmount, points;
        public Reward Reward => new Reward(rewardType, rewardAmount);
    }

    [Serializable]
    public class QuestRow
    {
        public string id, title, icon, stat, rewardType;
        public int target, rewardAmount, weight = 1, minLevel = 1;
        public Reward Reward => new Reward(rewardType, rewardAmount);
    }

    [Serializable]
    public class LoginRow
    {
        public int day, rewardAmount, rewardAmount2;
        public string rewardType, rewardType2;
        public Reward Reward => new Reward(rewardType, rewardAmount);
        public bool HasSecond => !string.IsNullOrEmpty(rewardType2) && rewardAmount2 > 0;
        public Reward Reward2 => new Reward(rewardType2, rewardAmount2);
        public Reward[] Rewards => HasSecond ? new[] { Reward, Reward2 } : new[] { Reward };
    }

    [Serializable] public class AchievementTable { public List<AchievementRow> rows = new List<AchievementRow>(); }
    [Serializable] public class QuestTable { public List<QuestRow> rows = new List<QuestRow>(); }
    [Serializable] public class LoginTable { public List<LoginRow> rows = new List<LoginRow>(); }

    public readonly struct Reward
    {
        public readonly string type;
        public readonly int amount;
        public Reward(string type, int amount) { this.type = type; this.amount = amount; }
        public override string ToString() => $"{amount} {type}";
    }

    /// Allowed rewardType values (Reference tab, column J).
    public static class RewardType
    {
        public const string Coins = "coins", Diamonds = "diamonds", Undo = "undo", Hint = "hint", Eraser = "eraser";
        public static readonly string[] All = { Coins, Diamonds, Undo, Hint, Eraser };
        public static readonly string[] Tools = { Undo, Hint, Eraser };
        public static bool IsTool(string t) => Array.IndexOf(Tools, t) >= 0;
    }

    /// Allowed stat values (Reference tab, column A). Adding one here also needs code that counts it (MetaModel.RecordWin).
    public static class Stat
    {
        public const string LevelsSolved = "levelsSolved", CrossingsCleared = "crossingsCleared",
            WinsWithoutUndo = "winsWithoutUndo", WinsWithoutHint = "winsWithoutHint", WinsWithMovesLeft = "winsWithMovesLeft",
            HintsUsed = "hintsUsed", MochiLevelsSolved = "mochiLevelsSolved", MochiLevelsCalm = "mochiLevelsCalm",
            LoginStreak = "loginStreak", QuestsCompleted = "questsCompleted", ChestsOpened = "chestsOpened";

        public static readonly string[] All =
        {
            LevelsSolved, CrossingsCleared, WinsWithoutUndo, WinsWithoutHint, WinsWithMovesLeft, HintsUsed,
            MochiLevelsSolved, MochiLevelsCalm, LoginStreak, QuestsCompleted, ChestsOpened,
        };

        /// Stats that make sense as a "today" counter. The rest are achievement-only.
        public static readonly string[] ForQuests =
        {
            LevelsSolved, CrossingsCleared, WinsWithoutUndo, WinsWithoutHint, WinsWithMovesLeft, HintsUsed,
            MochiLevelsSolved, MochiLevelsCalm,
        };
    }

    /// Allowed icon values (Reference tab, column F). The sprite is Resources/Sprites/icon_<key>.
    public static class MetaIcon
    {
        public static readonly string[] All = { "paw", "undo", "hint", "eraser", "check", "star", "calendar", "trophy", "gift" };
        public static string Sprite(string key) => "icon_" + key;
    }

    /// One achievement = all rows sharing an id, ordered by tier.
    public sealed class AchievementDef
    {
        public string id;
        public List<AchievementRow> tiers = new List<AchievementRow>();
        public string Title => tiers[0].title;
        public string Icon => tiers[0].icon;
        public string Stat => tiers[0].stat;
    }

    /// The three tables, checked and grouped. Build() never throws: rows with errors are reported and left out.
    public sealed class Catalog
    {
        public readonly List<AchievementDef> achievements = new List<AchievementDef>();
        public readonly List<QuestRow> quests = new List<QuestRow>();
        public readonly LoginRow[] login = new LoginRow[MetaConfig.LoginDays];
        public readonly List<string> errors = new List<string>();
        public bool Ok => errors.Count == 0;

        public static Catalog Build(AchievementTable a, QuestTable q, LoginTable l)
        {
            var c = new Catalog();
            var bad = CatalogValidator.Check(a, q, l, c.errors);

            foreach (var g in (a?.rows ?? new List<AchievementRow>()).Where(r => !bad.Contains(r)).GroupBy(r => r.id))
            {
                var def = new AchievementDef { id = g.Key, tiers = g.OrderBy(r => r.tier).ToList() };
                c.achievements.Add(def);
            }
            foreach (var r in q?.rows ?? new List<QuestRow>()) if (!bad.Contains(r)) c.quests.Add(r);
            foreach (var r in l?.rows ?? new List<LoginRow>())
                if (!bad.Contains(r) && r.day >= 1 && r.day <= MetaConfig.LoginDays) c.login[r.day - 1] = r;
            return c;
        }

        public AchievementDef Achievement(string id) => achievements.FirstOrDefault(d => d.id == id);
        public QuestRow Quest(string id) => quests.FirstOrDefault(r => r.id == id);
    }
}
