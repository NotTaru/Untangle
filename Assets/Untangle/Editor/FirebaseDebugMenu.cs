using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using Debug = UnityEngine.Debug;

namespace Untangle.EditorTools
{
    /// Untangle > Firebase: turns Firebase Analytics DebugView on or off for this game on every phone connected by USB,
    /// with the adb that ships with Unity's Android SDK. Same as running
    ///   adb shell setprop debug.firebase.analytics.app <package>   (on)
    ///   adb shell setprop debug.firebase.analytics.app .none.      (off)
    /// The setting lasts until the phone restarts. Turning it on also restarts the game, because Firebase only reads
    /// it when the app starts.
    static class FirebaseDebugMenu
    {
        const string Prop = "debug.firebase.analytics.app";
        const int TimeoutMs = 15000;

        [MenuItem("Untangle/Firebase/Turn on DebugView on phone", priority = 40)]
        static void TurnOn() => Apply(true);

        [MenuItem("Untangle/Firebase/Turn off DebugView", priority = 41)]
        static void TurnOff() => Apply(false);

        static void Apply(bool on)
        {
            string pkg = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string adb = FindAdb();
            if (adb == null)
            {
                Fail("Couldn't find adb. Install Android Build Support (with Android SDK) for this Unity version in Unity Hub.");
                return;
            }

            var phones = Devices(adb, out string error);
            if (error != null) { Fail("adb didn't run: " + error); return; }
            if (phones.Count == 0)
            {
                Fail("No phone found. Plug it in by USB, turn on USB debugging, and accept the \"Allow USB debugging?\" prompt on the phone.");
                return;
            }

            var report = new List<string>();
            foreach (var serial in phones)
            {
                Run(adb, $"-s {serial} shell setprop {Prop} {(on ? pkg : ".none.")}", out _, out _);
                Run(adb, $"-s {serial} shell getprop {Prop}", out string now, out _);
                now = now.Trim();
                bool ok = on ? now == pkg : now == ".none." || now.Length == 0;
                string line = $"{serial}: {(ok ? (on ? "DebugView on" : "DebugView off") : $"failed (reads \"{now}\")")}";

                if (ok && on)
                {
                    Run(adb, $"-s {serial} shell pm path {pkg}", out string installed, out _);
                    if (installed.Contains("package:"))
                    {
                        Run(adb, $"-s {serial} shell am force-stop {pkg}", out _, out _);
                        Run(adb, $"-s {serial} shell monkey -p {pkg} -c android.intent.category.LAUNCHER 1", out _, out _);
                        line += ", game restarted";
                    }
                    else line += " (game not installed yet: it takes effect when you install and open it)";
                }
                report.Add(line);
            }

            string msg = string.Join("\n", report);
            Debug.Log($"[Untangle] Firebase DebugView ({pkg}):\n{msg}");
            EditorUtility.DisplayDialog("Firebase DebugView",
                msg + (on ? "\n\nOpen Firebase > Analytics > DebugView. Stays on until the phone restarts."
                          : "\n\nTakes effect the next time the game starts."), "OK");
        }

        static void Fail(string message)
        {
            Debug.LogWarning("[Untangle] Firebase DebugView: " + message);
            EditorUtility.DisplayDialog("Firebase DebugView", message, "OK");
        }

        /// Serials of phones that are connected and authorized ("device" state).
        static List<string> Devices(string adb, out string error)
        {
            var list = new List<string>();
            if (!Run(adb, "devices", out string output, out error)) return list;
            foreach (var raw in output.Split('\n'))
            {
                var parts = raw.Trim().Split('\t');
                if (parts.Length == 2 && parts[1] == "device") list.Add(parts[0]);
                else if (parts.Length == 2 && parts[1] == "unauthorized")
                    Debug.LogWarning($"[Untangle] Firebase DebugView: {parts[0]} is unauthorized. Accept the USB debugging prompt on the phone.");
            }
            return list;
        }

        static string FindAdb()
        {
            var roots = new List<string>();
#if UNITY_ANDROID
            try { roots.Add(UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath); } catch (Exception) { }
#endif
            roots.Add(EditorPrefs.GetString("AndroidSdkRoot"));
            roots.Add(Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "SDK"));
            foreach (var root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                string adb = Path.Combine(root, "platform-tools", Path.DirectorySeparatorChar == '\\' ? "adb.exe" : "adb");
                if (File.Exists(adb)) return adb;
            }
            return null;
        }

        static bool Run(string exe, string args, out string output, out string error)
        {
            output = ""; error = null;
            try
            {
                using var p = Process.Start(new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                });
                output = p.StandardOutput.ReadToEnd();
                string err = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(TimeoutMs)) { try { p.Kill(); } catch (Exception) { } error = "timed out"; return false; }
                if (p.ExitCode != 0) { error = string.IsNullOrWhiteSpace(err) ? "exit code " + p.ExitCode : err.Trim(); return false; }
                return true;
            }
            catch (Exception e) { error = e.Message; return false; }
        }
    }
}
