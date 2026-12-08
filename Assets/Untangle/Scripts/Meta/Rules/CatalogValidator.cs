using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Untangle.Meta
{
    /// Checks the sheet data. Messages name the tab and the sheet row (header = row 1), so they can be fixed in the sheet.
    /// Used by Catalog.Build at runtime and by the editor importer before it writes any JSON.
    public static class CatalogValidator
    {
        static readonly Regex IdPattern = new Regex("^[a-z0-9_]+$");

        /// Adds a message per problem to errors and returns the rows that failed (Catalog.Build leaves them out).
        public static HashSet<object> Check(AchievementTable a, QuestTable q, LoginTable l, List<string> errors)
        {
            var bad = new HashSet<object>();
            CheckAchievements(a?.rows ?? new List<AchievementRow>(), errors, bad);
            CheckQuests(q?.rows ?? new List<QuestRow>(), errors, bad);
            CheckLogin(l?.rows ?? new List<LoginRow>(), errors, bad);
            return bad;
        }

        static void CheckAchievements(List<AchievementRow> rows, List<string> errors, HashSet<object> bad)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var e = new List<string>();
                if (string.IsNullOrEmpty(r.id) || !IdPattern.IsMatch(r.id)) e.Add($"id '{r.id}' must be lowercase letters, digits or _");
                if (r.tier < 1 || r.tier > MetaConfig.MaxTiers) e.Add($"tier {r.tier} must be 1 to {MetaConfig.MaxTiers}");
                Text(r.title, "title", e, true); Text(r.desc, "desc", e, true);
                if (!MetaIcon.All.Contains(r.icon)) e.Add($"unknown icon '{r.icon}'");
                if (!Stat.All.Contains(r.stat)) e.Add($"unknown stat '{r.stat}'");
                if (r.target < 1) e.Add("target must be 1 or more");
                RewardCheck(r.rewardType, r.rewardAmount, "reward", e);
                if (r.points < 0) e.Add("points can't be negative");
                Report("Achievements", i, r.id, r, e, errors, bad);
            }
            foreach (var g in rows.Where(r => !bad.Contains(r)).GroupBy(r => r.id))
            {
                var tiers = g.OrderBy(r => r.tier).ToList();
                string where = $"Achievements '{g.Key}'";
                bool broken = false;
                for (int t = 0; t < tiers.Count; t++)
                {
                    if (tiers[t].tier != t + 1) { errors.Add($"{where}: tiers must be 1, 2, 3 with no gaps or repeats"); broken = true; break; }
                    if (t > 0 && tiers[t].target <= tiers[t - 1].target) { errors.Add($"{where}: tier {t + 1} target must be higher than tier {t}"); broken = true; }
                    if (tiers[t].stat != tiers[0].stat) { errors.Add($"{where}: every tier must use the same stat"); broken = true; }
                }
                if (broken) foreach (var r in g) bad.Add(r);
            }
        }

        static void CheckQuests(List<QuestRow> rows, List<string> errors, HashSet<object> bad)
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var e = new List<string>();
                if (string.IsNullOrEmpty(r.id) || !IdPattern.IsMatch(r.id)) e.Add($"id '{r.id}' must be lowercase letters, digits or _");
                else if (!seen.Add(r.id)) e.Add($"id '{r.id}' is used twice");
                Text(r.title, "title", e, true);
                if (!MetaIcon.All.Contains(r.icon)) e.Add($"unknown icon '{r.icon}'");
                if (!Stat.ForQuests.Contains(r.stat)) e.Add($"stat '{r.stat}' can't be used for daily quests");
                if (r.target < 1) e.Add("target must be 1 or more");
                RewardCheck(r.rewardType, r.rewardAmount, "reward", e);
                if (r.weight < 1) e.Add("weight must be 1 or more");
                if (r.minLevel < 1) e.Add("minLevel must be 1 or more");
                Report("Quests", i, r.id, r, e, errors, bad);
            }
            int usable = rows.Where(r => !bad.Contains(r)).Select(r => r.stat).Distinct().Count();
            if (usable < MetaConfig.QuestsPerDay) errors.Add($"Quests: need quests with at least {MetaConfig.QuestsPerDay} different stats (found {usable})");
        }

        static void CheckLogin(List<LoginRow> rows, List<string> errors, HashSet<object> bad)
        {
            var days = new HashSet<int>();
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var e = new List<string>();
                if (r.day < 1 || r.day > MetaConfig.LoginDays) e.Add($"day {r.day} must be 1 to {MetaConfig.LoginDays}");
                else if (!days.Add(r.day)) e.Add($"day {r.day} is listed twice");
                RewardCheck(r.rewardType, r.rewardAmount, "reward", e);
                if (!string.IsNullOrEmpty(r.rewardType2) || r.rewardAmount2 != 0) RewardCheck(r.rewardType2, r.rewardAmount2, "second reward", e);
                Report("Login", i, "day " + r.day, r, e, errors, bad);
            }
            for (int d = 1; d <= MetaConfig.LoginDays; d++)
                if (!days.Contains(d)) errors.Add($"Login: day {d} is missing");
        }

        static void RewardCheck(string type, int amount, string what, List<string> e)
        {
            if (!RewardType.All.Contains(type)) e.Add($"unknown {what} type '{type}'");
            if (amount < 1) e.Add($"{what} amount must be 1 or more");
        }

        /// The TMP font atlases hold ASCII plus · – × ∞ (Figma Unity import note). Anything else would show as a box.
        public static bool TextOk(string s) => s == null || s.All(ch => (ch >= ' ' && ch <= '~') || ch == '·' || ch == '–' || ch == '×' || ch == '∞');

        static void Text(string s, string col, List<string> e, bool required)
        {
            if (required && string.IsNullOrWhiteSpace(s)) e.Add($"{col} is empty");
            else if (!TextOk(s)) e.Add($"{col} '{s}' has a character the game fonts can't show (use plain text and a straight ')");
        }

        static void Report(string tab, int index, string key, object row, List<string> e, List<string> errors, HashSet<object> bad)
        {
            if (e.Count == 0) return;
            bad.Add(row);
            foreach (var m in e) errors.Add($"{tab} row {index + 2} ({key}): {m}");
        }
    }
}
