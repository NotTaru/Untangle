using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace Untangle.Meta.EditorTools
{
    /// Sheet -> JSON. Three ways in, one way out:
    ///   Untangle > Meta > Pull From Google Sheet   (the sheet link in MetaSheetLink.txt, shared "Anyone with the link")
    ///   Untangle > Meta > Import CSV Files...      (File > Download > CSV of each tab, named Achievements/Quests/Login.csv)
    ///   Untangle > Meta > Validate Meta Data       (checks the JSON already in the project)
    /// Nothing is written unless every tab passes the checks in CatalogValidator.
    public static class MetaImporter
    {
        const string LinkFile = "Assets/Untangle/Editor/Meta/MetaSheetLink.txt";
        static readonly string[] Tabs = { "Achievements", "Quests", "Login" };

        // ------------------------------------------------------------ menu

        [MenuItem("Untangle/Meta/Pull From Google Sheet", priority = 40)]
        static void PullFromSheet()
        {
            string id = SheetId();
            if (id == null) { EditorUtility.DisplayDialog("Meta import", $"Put the Google Sheet link in {LinkFile} first.", "OK"); return; }
            var csv = new Dictionary<string, string>();
            try
            {
                for (int i = 0; i < Tabs.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("Meta import", "Downloading " + Tabs[i], i / (float)Tabs.Length);
                    string url = $"https://docs.google.com/spreadsheets/d/{id}/gviz/tq?tqx=out:csv&sheet={UnityWebRequest.EscapeURL(Tabs[i])}";
                    using var req = UnityWebRequest.Get(url);
                    var op = req.SendWebRequest();
                    while (!op.isDone) System.Threading.Thread.Sleep(20);
                    string text = req.downloadHandler?.text ?? "";
                    if (req.result != UnityWebRequest.Result.Success || text.TrimStart().StartsWith("<"))
                    {
                        EditorUtility.DisplayDialog("Meta import", $"Couldn't download the {Tabs[i]} tab ({req.error ?? "got a sign-in page"}).\n\n" +
                            "Share the sheet as \"Anyone with the link can view\", or download each tab as CSV and use Import CSV Files.", "OK");
                        return;
                    }
                    csv[Tabs[i]] = text;
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            Import(csv, "Google Sheet");
        }

        [MenuItem("Untangle/Meta/Import CSV Files...", priority = 41)]
        static void ImportCsvFiles()
        {
            string folder = EditorUtility.OpenFolderPanel("Folder with Achievements.csv, Quests.csv, Login.csv", "", "");
            if (string.IsNullOrEmpty(folder)) return;
            var csv = new Dictionary<string, string>();
            foreach (var tab in Tabs)
            {
                // accept "Achievements.csv" or the Google download name "Final Project - Achievements.csv"
                var file = Directory.GetFiles(folder, "*.csv").FirstOrDefault(f =>
                    string.Equals(Path.GetFileNameWithoutExtension(f), tab, StringComparison.OrdinalIgnoreCase) ||
                    Path.GetFileNameWithoutExtension(f).EndsWith("- " + tab, StringComparison.OrdinalIgnoreCase));
                if (file == null) { EditorUtility.DisplayDialog("Meta import", $"No {tab}.csv in that folder.", "OK"); return; }
                csv[tab] = File.ReadAllText(file);
            }
            Import(csv, folder);
        }

        [MenuItem("Untangle/Meta/Validate Meta Data", priority = 42)]
        public static bool Validate()
        {
            var a = Read<AchievementTable>(MetaFiles.Achievements);
            var q = Read<QuestTable>(MetaFiles.Quests);
            var l = Read<LoginTable>(MetaFiles.Login);
            var c = Catalog.Build(a, q, l);
            if (!c.Ok) { Debug.LogError("[Untangle] Meta data has problems:\n" + string.Join("\n", c.errors)); return false; }
            Debug.Log($"[Untangle] Meta data OK · {c.achievements.Count} achievements ({c.achievements.Sum(d => d.tiers.Count)} tiers) · {c.quests.Count} quests · 7 login days");
            return true;
        }

        // ------------------------------------------------------------ import

        /// Parses the three CSVs, checks them, and only then writes the JSON files.
        public static bool Import(Dictionary<string, string> csv, string source)
        {
            var problems = new List<string>();
            var a = new AchievementTable { rows = ParseRows<AchievementRow>("Achievements", csv["Achievements"], problems) };
            var q = new QuestTable { rows = ParseRows<QuestRow>("Quests", csv["Quests"], problems) };
            var l = new LoginTable { rows = ParseRows<LoginRow>("Login", csv["Login"], problems) };
            var c = Catalog.Build(a, q, l);
            problems.AddRange(c.errors);
            if (problems.Count > 0)
            {
                Debug.LogError($"[Untangle] Meta import from {source} stopped, nothing was written:\n" + string.Join("\n", problems));
                EditorUtility.DisplayDialog("Meta import", $"{problems.Count} problem(s), nothing was written. See the Console.\n\n" + string.Join("\n", problems.Take(8)), "OK");
                return false;
            }
            Directory.CreateDirectory(MetaFiles.Folder);
            File.WriteAllText(MetaFiles.Path(MetaFiles.Achievements), JsonUtility.ToJson(a, true));
            File.WriteAllText(MetaFiles.Path(MetaFiles.Quests), JsonUtility.ToJson(q, true));
            File.WriteAllText(MetaFiles.Path(MetaFiles.Login), JsonUtility.ToJson(l, true));
            AssetDatabase.Refresh();
            Debug.Log($"[Untangle] Meta import from {source}: {a.rows.Count} achievement rows, {q.rows.Count} quests, {l.rows.Count} login days written to {MetaFiles.Folder}");
            return true;
        }

        static T Read<T>(string name) where T : new()
        {
            string path = MetaFiles.Path(name);
            if (!File.Exists(path)) { Debug.LogError("[Untangle] Missing " + path); return new T(); }
            try { return JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? new T(); }
            catch (Exception e) { Debug.LogError($"[Untangle] {path}: {e.Message}"); return new T(); }
        }

        static string SheetId()
        {
            if (!File.Exists(LinkFile)) return null;
            string link = File.ReadAllText(LinkFile).Trim();
            int i = link.IndexOf("/d/", StringComparison.Ordinal);
            if (i < 0) return string.IsNullOrEmpty(link) ? null : link;
            string rest = link.Substring(i + 3);
            int end = rest.IndexOf('/');
            return end < 0 ? rest : rest.Substring(0, end);
        }

        // ------------------------------------------------------------ CSV -> rows (by column name)

        /// Header names are matched to the row class fields by name (case-insensitive). Unknown columns are ignored,
        /// empty cells keep the field's default (weight and minLevel default to 1), empty rows are skipped.
        public static List<T> ParseRows<T>(string tab, string csv, List<string> problems) where T : new()
        {
            var rows = new List<T>();
            var table = ParseCsv(csv);
            if (table.Count == 0) { problems.Add($"{tab}: the tab is empty"); return rows; }
            var fields = typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance).ToDictionary(f => f.Name.ToLowerInvariant());
            var header = table[0].Select(h => h.Trim()).ToList();
            var map = new FieldInfo[header.Count];
            for (int c = 0; c < header.Count; c++) fields.TryGetValue(header[c].ToLowerInvariant(), out map[c]);
            foreach (var f in fields.Values)
                if (!header.Any(h => h.Equals(f.Name, StringComparison.OrdinalIgnoreCase)) && !Optional(f.Name))
                    problems.Add($"{tab}: column '{f.Name}' is missing from the header row");

            for (int r = 1; r < table.Count; r++)
            {
                var cells = table[r];
                if (cells.All(string.IsNullOrWhiteSpace)) continue;
                var row = new T();
                for (int c = 0; c < map.Length && c < cells.Count; c++)
                {
                    var f = map[c];
                    string v = cells[c].Trim();
                    if (f == null || v.Length == 0) continue;
                    if (f.FieldType == typeof(int))
                    {
                        if (double.TryParse(v.Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d))
                            f.SetValue(row, (int)Math.Round(d));
                        else problems.Add($"{tab} row {r + 1}: {f.Name} '{v}' is not a number");
                    }
                    else f.SetValue(row, v);
                }
                rows.Add(row);
            }
            return rows;
        }

        static bool Optional(string field) => field == "rewardType2" || field == "rewardAmount2" || field == "weight" || field == "minLevel" || field == "points";

        /// RFC 4180 CSV: quoted cells, doubled quotes, commas and line breaks inside quotes.
        public static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (ch == '"') quoted = false;
                    else cell.Append(ch);
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (ch == '\n' || ch == '\r')
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString()); cell.Clear();
                    rows.Add(row); row = new List<string>();
                }
                else cell.Append(ch);
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
