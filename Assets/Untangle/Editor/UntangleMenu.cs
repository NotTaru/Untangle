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

        /// For testing "not enough coins" (Need coins sheet, Out of moves). Works in Play mode too: the pills update at once.
        [MenuItem("Untangle/Debug/Remove All Coins + Diamonds")]
        static void Broke()
        {
            if (EditorApplication.isPlaying)
            {
                // the running game holds its own copy of the save: change that one, or it would write the old balance back
                var data = Untangle.Game.Save.Data;
                data.coins = 0; data.diamonds = 0;
                Untangle.Game.Save.Commit();   // saves and redraws the coin/diamond pills
                Debug.Log("[Untangle] Coins and diamonds set to 0");
                return;
            }
            var json = PlayerPrefs.GetString("untangle.save.v1", "");
            var d = string.IsNullOrEmpty(json) ? new Untangle.Game.SaveData() : JsonUtility.FromJson<Untangle.Game.SaveData>(json);
            d.coins = 0; d.diamonds = 0;
            PlayerPrefs.SetString("untangle.save.v1", JsonUtility.ToJson(d)); PlayerPrefs.Save();
            Debug.Log("[Untangle] Save now has 0 coins and 0 diamonds");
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

        const string SoundLibraryAsset = "Assets/Untangle/Resources/" + Untangle.Game.SoundLibrary.ResourcePath + ".asset";

        static Untangle.Game.SoundLibrary LoadOrCreateSoundLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<Untangle.Game.SoundLibrary>(SoundLibraryAsset);
            if (lib != null) return lib;
            lib = ScriptableObject.CreateInstance<Untangle.Game.SoundLibrary>();
            AssetDatabase.CreateAsset(lib, SoundLibraryAsset);
            return lib;
        }

        /// Creates the Sound Library if needed and fills its empty slots from Resources/Audio/<cue> and Resources/Audio/Music/<track>.
        /// Slots that already have a clip are left alone.
        [MenuItem("Untangle/Audio/Fill Library From Resources")]
        static void FillSoundLibrary()
        {
            var lib = LoadOrCreateSoundLibrary();
            int filled = 0;
            foreach (var kv in lib.Sfx)
            {
                if (kv.Value.clip != null) continue;
                var clip = Resources.Load<AudioClip>("Audio/" + kv.Key);
                if (clip != null) { kv.Value.clip = clip; filled++; }
            }
            foreach (var m in Untangle.Game.Cue.AllMusic)
            {
                if (lib.Music(m) != null) continue;
                var clip = Resources.Load<AudioClip>("Audio/Music/" + m);
                if (clip != null) { lib.SetMusic(m, clip); filled++; }
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Selection.activeObject = lib;
            Debug.Log($"[Untangle] Sound Library: filled {filled} empty slot(s) from Resources/Audio ({SoundLibraryAsset})");
        }

        /// Which Sound Library slots are still empty, and which clips under Resources/Audio no slot uses.
        [MenuItem("Untangle/Audio/Report Missing Clips")]
        static void ReportAudio()
        {
            var lib = AssetDatabase.LoadAssetAtPath<Untangle.Game.SoundLibrary>(SoundLibraryAsset);
            if (lib == null) { Debug.LogWarning($"[Untangle] Audio: no Sound Library at {SoundLibraryAsset}. Run Untangle > Audio > Fill Library From Resources."); return; }
            var used = new System.Collections.Generic.HashSet<AudioClip>();
            var sb = new StringBuilder();
            int missing = 0, total = 0;
            void Check(string name, AudioClip clip)
            {
                total++;
                if (clip != null) { used.Add(clip); return; }
                missing++; sb.AppendLine("   empty     " + name);
            }
            foreach (var kv in lib.Sfx) Check(kv.Key, kv.Value.clip);
            foreach (var m in Untangle.Game.Cue.AllMusic) Check("music: " + m, lib.Music(m));
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio"))
                if (!used.Contains(clip)) sb.AppendLine($"   unused    {AssetDatabase.GetAssetPath(clip)}");
            Debug.Log($"[Untangle] Audio: {total - missing} of {total} slots filled\n" + sb, lib);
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
