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
                sb.AppendLine($"Level {d.id}: start {r.startCrossings}, optimal {r.optimal}, limit {(r.moveLimit < 0 ? "∞" : r.moveLimit.ToString())}");
                foreach (var e in r.errors) sb.AppendLine("   ERROR " + e);
                foreach (var w in r.warnings) sb.AppendLine("   warn  " + w);
            }
            if (errors > 0) Debug.LogError("[Untangle] Level validation\n" + sb); else Debug.Log("[Untangle] Level validation\n" + sb);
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
        }
    }
}
