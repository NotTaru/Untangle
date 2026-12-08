using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Untangle.EditorTools
{
    /// Untangle ▸ Validate UI Prefabs: lists every empty object reference on the game's UI prefabs and in Main.unity,
    /// so a broken hookup shows up before Play instead of as a NullReferenceException.
    public static class UIPrefabValidator
    {
        // references that are empty on purpose
        static readonly HashSet<string> Optional = new HashSet<string>
        {
            "SlotView.board", "YarnView.board",          // set by BoardView at runtime
            "CurrencyPill.plus",                         // only the Diamond Pill has a "+"
            "StatChip.barTrack", "StatChip.barFill",     // only Crossings has the progress bar
            "SheetView.closeButton",                     // centered sheets (Win, Mechanic Intro) have no X
            "DashedOutline.m_Material",                  // default UI material
        };

        [MenuItem("Untangle/Validate UI Prefabs")]
        public static void ValidateMenu()
        {
            var report = Validate(out int problems);
            if (problems == 0) Debug.Log("[Untangle] UI prefabs OK: every reference is assigned.");
            else Debug.LogError($"[Untangle] {problems} empty UI reference(s):\n{report}");
        }

        public static string Validate(out int problems)
        {
            var sb = new StringBuilder();
            problems = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Untangle/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                problems += Check(go, path, sb);
            }
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                problems += Check(root, "scene/" + root.name, sb);
            return sb.ToString();
        }

        static int Check(GameObject go, string where, StringBuilder sb)
        {
            int n = 0;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) { sb.AppendLine($"{where}: missing script"); n++; continue; }
                if (mb.GetType().Namespace == null || !mb.GetType().Namespace.StartsWith("Untangle")) continue;
                var it = new SerializedObject(mb).GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue != null || it.name == "m_Script") continue;
                    string key = mb.GetType().Name + "." + it.propertyPath;
                    if (Optional.Contains(key)) continue;
                    sb.AppendLine($"{where} › {mb.gameObject.name}: {key} is empty");
                    n++;
                }
            }
            return n;
        }
    }
}
