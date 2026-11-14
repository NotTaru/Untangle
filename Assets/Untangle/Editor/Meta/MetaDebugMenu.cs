using UnityEditor;
using UnityEngine;

namespace Untangle.Meta.EditorTools
{
    /// Untangle > Debug items for the meta save. The game save (coins, levels) is not touched.
    public static class MetaDebugMenu
    {
        [MenuItem("Untangle/Debug/Reset Meta Data (quests, login, achievements, shop)", priority = 120)]
        static void ResetMeta()
        {
            if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Meta", "Stop Play mode first: the running game would save its copy again.", "OK"); return; }
            PlayerPrefs.DeleteKey(MetaFiles.SaveKey);
            PlayerPrefs.Save();
            Debug.Log("[Untangle] Meta save cleared (" + MetaFiles.SaveKey + ")");
        }

        [MenuItem("Untangle/Debug/Log Meta Save", priority = 121)]
        static void LogMeta() => Debug.Log("[Untangle] " + MetaFiles.SaveKey + ":\n" + PlayerPrefs.GetString(MetaFiles.SaveKey, "(empty)"));
    }
}
