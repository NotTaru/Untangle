#if UNITY_ANDROID
using System;
using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace Untangle.EditorTools
{
    /// Android builds: makes Gradle accept the project path when it contains a space ("E:\unity projects\...").
    /// The External Dependency Manager writes Firebase's local Maven repo into settings.gradle as
    ///   def unityProjectPath = $/file:///E:/unity projects/Untangle/$.replace("\\", "/")
    /// and Gradle 9 rejects a file: URI with a raw space ("Cannot convert URI ... to a file").
    /// After Unity generates the Gradle project, this appends .replace(" ", "%20") to that line.
    /// settingsTemplate.gradle can't be fixed by hand: the resolver rewrites that line on every resolve.
    class GradleSpacePathFix : IPostGenerateGradleAndroidProject
    {
        const string Escape = ".replace(\" \", \"%20\")";

        public int callbackOrder => 1000;   // after other post-processors

        /// path = the generated unityLibrary folder; settings.gradle is in its parent.
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            try { Patch(Path.Combine(Path.GetDirectoryName(path.TrimEnd('/', '\\')), "settings.gradle")); }
            catch (Exception e) { Debug.LogException(e); }
        }

        internal static bool Patch(string settingsFile)
        {
            if (!File.Exists(settingsFile)) return false;
            var lines = File.ReadAllLines(settingsFile);
            bool changed = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i];
                if (!l.Contains("def unityProjectPath") || !l.Contains("$/file:///") || l.Contains("%20")) continue;
                lines[i] = l.TrimEnd() + Escape;
                changed = true;
            }
            if (!changed) return false;
            File.WriteAllLines(settingsFile, lines);
            Debug.Log("[Untangle] Gradle: escaped spaces in the project path in settings.gradle");
            return true;
        }
    }
}
#endif
