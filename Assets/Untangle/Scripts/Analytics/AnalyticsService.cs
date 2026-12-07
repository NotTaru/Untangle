using System;
using System.Collections.Generic;
using System.Text;
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;
using Firebase.Extensions;
using Untangle.Game;
using UnityEngine;

namespace Untangle.Analytics
{
    /// Sends game events to Firebase Analytics and starts Crashlytics. It only listens to the game hooks
    /// (Scripts/Game/Hooks); the game never references it.
    ///   GameSignals.AttemptStarted          -> level_start
    ///   GameSignals.LevelWon / LevelLost    -> level_end (success 1 / 0)
    ///   GameSignals.ToolUsed                -> tool_used
    ///   GameSignals.AdImpression            -> ad_impression (revenue in USD)
    ///   GameSignals.CurrencyEarned / Spent  -> earn_virtual_currency / spend_virtual_currency
    /// Firebase runs on Android/iOS devices only; in the Editor and on desktop each event is written to the Console.
    /// Events raised before Firebase is ready are queued. If Firebase can't start, analytics stays off and the
    /// game plays as before.
    public static class AnalyticsService
    {
        const int MaxQueued = 200;

        enum Status { Off, Starting, Ready }
        static Status status;
        static int level = -1;
        static readonly List<Event> queue = new List<Event>();

        static bool OnDevice => Application.isMobilePlatform && !Application.isEditor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { status = Status.Off; level = -1; queue.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            GameSignals.AttemptStarted += OnAttemptStarted;
            GameSignals.LevelWon += OnLevelWon;
            GameSignals.LevelLost += OnLevelLost;
            GameSignals.ToolUsed += OnToolUsed;
            GameSignals.AdImpression += OnAdImpression;
            GameSignals.CurrencyEarned += OnCurrencyEarned;
            GameSignals.CurrencySpent += OnCurrencySpent;

            if (!OnDevice)
            {
                Debug.Log("[Untangle] Analytics: not on a device, events are only logged here");
                return;
            }

            status = Status.Starting;
            if (Debug.isDebugBuild) CrashTestButton.Create();
            try
            {
                FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(t =>
                {
                    if (t.IsFaulted || t.IsCanceled) { Fail(t.Exception?.ToString() ?? "cancelled"); return; }
                    if (t.Result != DependencyStatus.Available) { Fail(t.Result.ToString()); return; }
                    try
                    {
                        _ = FirebaseApp.DefaultInstance;   // creating the default app also starts Crashlytics
                        status = Status.Ready;
                        Debug.Log("[Untangle] Analytics: Firebase ready");
                        if (level > 0) Crashlytics.SetCustomKey("level", level.ToString());
                        foreach (var e in queue) Send(e);
                        queue.Clear();
                    }
                    catch (Exception e) { Fail(e.ToString()); }
                });
            }
            catch (Exception e) { Fail(e.ToString()); }
        }

        static void Fail(string why)
        {
            status = Status.Off;
            queue.Clear();
            Debug.LogWarning("[Untangle] Analytics: Firebase unavailable, analytics is off for this session: " + why);
        }

        // ------------------------------------------------------------ game signals -> events

        static void OnAttemptStarted(int id)
        {
            level = id;
            if (status == Status.Ready)
                try { Crashlytics.SetCustomKey("level", id.ToString()); } catch (Exception e) { Debug.LogException(e); }
            Log(new Event(FirebaseAnalytics.EventLevelStart).Add(FirebaseAnalytics.ParameterLevelName, LevelName(id)).Add("level", id));
        }

        static void OnLevelWon(LevelWinInfo w)
        {
            Log(new Event(FirebaseAnalytics.EventLevelEnd)
                .Add(FirebaseAnalytics.ParameterLevelName, LevelName(w.level))
                .Add("level", w.level)
                .Add(FirebaseAnalytics.ParameterSuccess, 1)
                .Add("moves_used", w.movesUsed)
                .Add("moves_left", w.movesLeft)          // -1 when the level has no move limit
                .Add("start_crossings", w.startCrossings)
                .Add("obstacles", w.obstacles)
                .Add("first_clear", w.firstClear ? 1 : 0));
        }

        static void OnLevelLost(int id)
        {
            Log(new Event(FirebaseAnalytics.EventLevelEnd)
                .Add(FirebaseAnalytics.ParameterLevelName, LevelName(id))
                .Add("level", id)
                .Add(FirebaseAnalytics.ParameterSuccess, 0));
        }

        static void OnToolUsed(ToolKind t)
        {
            Log(new Event("tool_used").Add("tool", t.ToString().ToLowerInvariant()).Add("level", level));
        }

        static void OnAdImpression(AdImpressionInfo a)
        {
            var e = new Event(FirebaseAnalytics.EventAdImpression)
                .Add(FirebaseAnalytics.ParameterAdPlatform, a.platform)
                .Add(FirebaseAnalytics.ParameterAdSource, a.network)
                .Add(FirebaseAnalytics.ParameterAdFormat, a.format)
                .Add(FirebaseAnalytics.ParameterAdUnitName, a.adUnit)
                .Add("placement", a.placement)
                .Add("precision", a.precision);
            if (a.revenue.HasValue)
                e.Add(FirebaseAnalytics.ParameterValue, a.revenue.Value).Add(FirebaseAnalytics.ParameterCurrency, "USD");
            Log(e);
        }

        static void OnCurrencyEarned(bool diamonds, int amount, string source)
        {
            Log(new Event(FirebaseAnalytics.EventEarnVirtualCurrency)
                .Add(FirebaseAnalytics.ParameterVirtualCurrencyName, diamonds ? "diamonds" : "coins")
                .Add(FirebaseAnalytics.ParameterValue, amount)
                .Add("earn_source", source));   // "source" is Firebase's campaign parameter
        }

        static void OnCurrencySpent(bool diamonds, int amount, string item)
        {
            Log(new Event(FirebaseAnalytics.EventSpendVirtualCurrency)
                .Add(FirebaseAnalytics.ParameterVirtualCurrencyName, diamonds ? "diamonds" : "coins")
                .Add(FirebaseAnalytics.ParameterValue, amount)
                .Add(FirebaseAnalytics.ParameterItemName, item)
                .Add("level", level));
        }

        static string LevelName(int id) => "level_" + id;

        // ------------------------------------------------------------ sending

        static void Log(Event e)
        {
            switch (status)
            {
                case Status.Ready: Send(e); break;
                case Status.Starting: if (queue.Count < MaxQueued) queue.Add(e); break;
                default: if (!OnDevice) Debug.Log("[Untangle] Analytics: " + e); break;   // Editor / desktop
            }
        }

        static void Send(Event e)
        {
            if (Debug.isDebugBuild) Debug.Log("[Untangle] Analytics: " + e);
            try
            {
                var ps = new Parameter[e.ps.Count];
                for (int i = 0; i < ps.Length; i++)
                {
                    var p = e.ps[i];
                    ps[i] = p.s != null ? new Parameter(p.key, p.s) : p.d.HasValue ? new Parameter(p.key, p.d.Value) : new Parameter(p.key, p.l);
                }
                FirebaseAnalytics.LogEvent(e.name, ps);
            }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// An event waiting to be sent. Firebase Parameter objects are only made in Send, so the Editor never
        /// touches the native SDK.
        sealed class Event
        {
            public readonly string name;
            public readonly List<(string key, string s, long l, double? d)> ps = new List<(string, string, long, double?)>();

            public Event(string name) { this.name = name; }

            public Event Add(string key, string value) { if (!string.IsNullOrEmpty(value)) ps.Add((key, value, 0, null)); return this; }
            public Event Add(string key, long value) { ps.Add((key, null, value, null)); return this; }
            public Event Add(string key, double value) { ps.Add((key, null, 0, value)); return this; }

            public override string ToString()
            {
                var sb = new StringBuilder(name);
                foreach (var p in ps) sb.Append(' ').Append(p.key).Append('=').Append(p.s ?? (p.d.HasValue ? p.d.Value.ToString("0.######") : p.l.ToString()));
                return sb.ToString();
            }
        }

        // ------------------------------------------------------------ Crashlytics test (development builds only)

        /// "Crash test" button on the Home screen of development builds. Tap it twice: the app crashes for real,
        /// and Crashlytics sends the report the next time the app is opened.
        sealed class CrashTestButton : MonoBehaviour
        {
            float armedUntil = -1f;
            GUIStyle style;

            public static void Create()
            {
                var go = new GameObject("[Analytics crash test]");
                DontDestroyOnLoad(go);
                go.AddComponent<CrashTestButton>();
            }

            void OnGUI()
            {
                if (App.I == null || App.I.Home == null || !App.I.Home.gameObject.activeInHierarchy || AdService.Showing) return;
                float s = Screen.dpi > 0 ? Screen.dpi / 160f : 2f;
                style ??= new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(11 * s) };
                var sa = Screen.safeArea;
                float w = 120 * s, h = 30 * s, pad = 6 * s;
                // GUI y runs from the top; safeArea from the bottom
                var r = new Rect(sa.xMin + pad, Screen.height - sa.yMin - h - pad, w, h);
                bool armed = Time.unscaledTime < armedUntil;
                if (!GUI.Button(r, armed ? "Tap again: CRASH" : "Crash test", style)) return;
                if (!armed) { armedUntil = Time.unscaledTime + 3f; return; }
                try { Crashlytics.Log("Crash test button"); } catch (Exception) { }
                UnityEngine.Diagnostics.Utils.ForceCrash(UnityEngine.Diagnostics.ForcedCrashCategory.Abort);
            }
        }
    }
}
