using System.IO;
using System.Linq;
using System.Text;
using Untangle.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Untangle.EditorTools
{
    public static class UntangleMenu
    {
        public const string MainScene = "Assets/Untangle/Scenes/Main.unity";

        [MenuItem("Untangle/Open Main Scene", priority = 20)]
        static void OpenMain() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(MainScene); }

        [MenuItem("Untangle/Validate All Levels", priority = 21)]
        static void ValidateAll()
        {
            var sb = new StringBuilder();
            int errors = 0;
            foreach (var f in Directory.GetFiles(LevelEditorWindow.LevelFolder, "*.json").OrderBy(x => x))
            {
                var d = JsonUtility.FromJson<LevelData>(File.ReadAllText(f));
                var r = LevelValidator.Validate(d);
                errors += r.errors.Count;
                var df = r.difficulty;
                sb.AppendLine($"Level {d.id} [{Progression.TierOf(d)}]: start {r.startCrossings}, optimal {r.optimal}, limit {(r.moveLimit < 0 ? "∞" : r.moveLimit.ToString())}" +
                    (df != null && df.Solved ? $", difficulty {df.score:0.0}, solutions {df.SolutionsText}, first moves {df.firstMoves}, worse-before-better {(df.worseBeforeBetter ? "yes" : "no")}, greedy win {df.greedyWin:P0}" : ""));
                foreach (var e in r.errors) sb.AppendLine("   ERROR " + e);
                foreach (var w in r.warnings) sb.AppendLine("   warn  " + w);
            }
            if (errors > 0) Debug.LogError("[Untangle] Level validation\n" + sb); else Debug.Log("[Untangle] Level validation\n" + sb);
        }

        [MenuItem("Untangle/Generate Missing Levels (50-level plan)", priority = 22)]
        static void GenerateMissing()
        {
            var missing = LevelCurve.Ids.Where(id => !File.Exists($"{LevelEditorWindow.LevelFolder}/level_{id:000}.json")).OrderBy(x => x).ToList();
            if (missing.Count == 0) { EditorUtility.DisplayDialog("Untangle", "Every level in the plan already has a file.", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Generate levels", $"Generate {missing.Count} levels ({string.Join(", ", missing)})? Existing files are not touched.", "Generate", "Cancel")) return;
            var sb = new StringBuilder();
            try
            {
                for (int k = 0; k < missing.Count; k++)
                {
                    int id = missing[k];
                    var s = LevelCurve.For(id);
                    bool cancel = false;
                    var list = LevelGenerator.Generate(s, t =>
                        !(cancel = EditorUtility.DisplayCancelableProgressBar("Untangle generator", $"Level {id} ({k + 1}/{missing.Count}) · {s.tier}", (k + t) / missing.Count)));
                    if (cancel) break;
                    if (list.Count == 0) { sb.AppendLine($"Level {id}: no candidates"); continue; }
                    string path = $"{LevelEditorWindow.LevelFolder}/level_{id:000}.json";
                    File.WriteAllText(path, JsonUtility.ToJson(list[0].level, true));
                    sb.AppendLine($"Level {id}: {list[0].Summary}");
                }
            }
            finally { EditorUtility.ClearProgressBar(); AssetDatabase.Refresh(); }
            Debug.Log("[Untangle] Generated levels\n" + sb);
        }

        [MenuItem("Untangle/Debug/Unlock All Levels")]
        static void UnlockAll() => Edit(s => s.Replace("\"unlockAll\":false", "\"unlockAll\":true"), "All levels unlocked");

        [MenuItem("Untangle/Debug/Add 500 Coins + 100 Diamonds")]
        static void Rich()
        {
            var json = PlayerPrefs.GetString("untangle.save.v1", "");
            var d = string.IsNullOrEmpty(json) ? new Untangle.Game.SaveData() : JsonUtility.FromJson<Untangle.Game.SaveData>(json);
            d.coins += 500; d.diamonds += 100;
            PlayerPrefs.SetString("untangle.save.v1", JsonUtility.ToJson(d)); PlayerPrefs.Save();
            Debug.Log($"[Untangle] Save now has {d.coins} coins and {d.diamonds} diamonds (restart Play mode to see it)");
        }

        [MenuItem("Untangle/Debug/Reset Save Data")]
        static void ResetSave() { PlayerPrefs.DeleteKey("untangle.save.v1"); PlayerPrefs.Save(); Debug.Log("[Untangle] Save data cleared"); }

        static void Edit(System.Func<string, string> f, string msg)
        {
            var json = PlayerPrefs.GetString("untangle.save.v1", "");
            if (string.IsNullOrEmpty(json)) json = JsonUtility.ToJson(new Untangle.Game.SaveData());
            PlayerPrefs.SetString("untangle.save.v1", f(json)); PlayerPrefs.Save();
            Debug.Log("[Untangle] " + msg);
        }

        /// Which sound cues and music tracks still have no clip, and which clips match no cue (a typo in the file name).
        [MenuItem("Untangle/Audio/Report Missing Clips")]
        static void ReportAudio()
        {
            var expected = new System.Collections.Generic.HashSet<string>();
            var sb = new StringBuilder();
            int missing = 0;
            void Check(string path)
            {
                expected.Add(path);
                if (Resources.Load<AudioClip>(path) != null) return;
                missing++; sb.AppendLine("   missing   Resources/" + path);
            }
            foreach (var c in Untangle.Game.Cue.AllSfx) Check("Audio/" + c);
            foreach (var m in Untangle.Game.Cue.AllMusic) Check("Audio/Music/" + m);
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio"))
            {
                string path = AssetDatabase.GetAssetPath(clip).Replace('\\', '/');
                int i = path.IndexOf("/Resources/");
                string key = i >= 0 ? System.IO.Path.ChangeExtension(path.Substring(i + "/Resources/".Length), null) : path;
                if (!expected.Contains(key)) sb.AppendLine($"   unused    {path} (no cue has this name)");
            }
            int total = expected.Count;
            Debug.Log($"[Untangle] Audio: {total - missing} of {total} clips present\n" + sb);
        }

        [MenuItem("Untangle/Reimport Sprites")]
        static void Reimport() { AssetDatabase.ImportAsset("Assets/Untangle/Resources/Sprites", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); }
    }

    /// Sprites from Figma: crisp, no mipmaps, uncompressed (switch to an ASTC Sprite Atlas before release).
    public class UntangleSpriteImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("Assets/Untangle/Resources/Sprites/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            // Prefabs reference these sprites directly, so mesh type and 9-slice borders live in the import settings
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePixelsPerUnit = 100;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            ti.SetTextureSettings(settings);
            var file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            ti.spriteBorder = file == "ui_round" ? new Vector4(42, 42, 42, 42) : Vector4.zero;
        }
    }
}
