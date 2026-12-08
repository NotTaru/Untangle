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
    ///   GameSignals.AttemptStarted          -> level_start (and level_end restart/quit for an attempt left open)
    ///   GameSignals.LevelWon                -> level_end result=win
    ///   GameSignals.LevelLost               -> nothing yet: the attempt waits for the Out of Moves choice
    ///   GameSignals.OutOfMovesChosen        -> out_of_moves, then level_end result=lose unless the choice was Undo
    ///   GameSignals.LevelExited             -> level_end result=quit
    ///   GameSignals.ToolUsed                -> tool_used
    ///   GameSignals.AdImpression            -> ad_impression (revenue in USD)
    ///   GameSignals.CurrencyEarned / Spent  -> earn_virtual_currency / spend_virtual_currency
    /// Every attempt gets exactly one level_end, with attempt (this player's Nth start of the level) and duration_sec
    /// (time in the attempt; background and ads not counted). An attempt still open when the app goes to the background
    /// is saved, and if the app is closed from there, its level_end (quit, or lose on Out of Moves) is sent on the next launch.
    /// Firebase runs on Android/iOS devices only; in the Editor and on desktop each event is written to the Console.
    /// Events raised before Firebase is ready are queued. If Firebase can't start, analytics stays off and the
    /// game plays as before.
    public static class AnalyticsService
    {
        const int MaxQueued = 200;
        const string OpenAttemptKey = "analytics_open_attempt";
        const string AttemptCountKey = "analytics_attempts_";

        enum Status { Off, Starting, Ready }
        static Status status;
        static int level = -1;     // last level started; ads, currency and tools are tagged with it
        static Attempt open;       // attempt in progress, null when none
        static readonly List<Event> queue = new List<Event>();

        sealed class Attempt
        {
            public int level, number;
            public float seconds;
            public bool lost;      // out of moves, waiting for the player's choice
        }

        static bool OnDevice => Application.isMobilePlatform && !Application.isEditor;
        static int LevelOrZero => Mathf.Max(0, level);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { status = Status.Off; level = -1; open = null; queue.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            GameSignals.AttemptStarted += OnAttemptStarted;
            GameSignals.LevelWon += OnLevelWon;
            GameSignals.LevelLost += OnLevelLost;
            GameSignals.OutOfMovesChosen += OnOutOfMovesChosen;
            GameSignals.LevelExited += OnLevelExited;
            GameSignals.ToolUsed += OnToolUsed;
            GameSignals.AdImpression += OnAdImpression;
            GameSignals.CurrencyEarned += OnCurrencyEarned;
            GameSignals.CurrencySpent += OnCurrencySpent;
            AttemptClock.Create();

            if (!OnDevice)
            {
                Debug.Log("[Untangle] Analytics: not on a device, events are only logged here");
                SendSavedAttempt();
                return;
            }

            status = Status.Starting;
            SendSavedAttempt();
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
            // an attempt that never got a level_end: Pause > Restart (same level), or left some other way
            if (open != null) EndAttempt(open.lost ? "lose" : open.level == id ? "restart" : "quit");
            level = id;
            open = new Attempt { level = id, number = NextAttemptNumber(id) };
            if (status == Status.Ready)
                try { Crashlytics.SetCustomKey("level", id.ToString()); } catch (Exception e) { Debug.LogException(e); }
            Log(new Event(FirebaseAnalytics.EventLevelStart)
                .Add(FirebaseAnalytics.ParameterLevelName, LevelName(id))
                .Add("level", id)
                .Add("attempt", open.number));
        }

        static void OnLevelWon(LevelWinInfo w)
        {
            Log(LevelEnd(w.level, "win")
                .Add("moves_used", w.movesUsed)
                .Add("moves_left", w.movesLeft)          // -1 when the level has no move limit
                .Add("start_crossings", w.startCrossings)
                .Add("obstacles", w.obstacles)
                .Add("first_clear", w.firstClear ? 1 : 0));
        }

        /// Out of moves isn't the end yet: Undo on Out of Moves continues the same attempt (a revive).
        static void OnLevelLost(int id)
        {
            if (open != null && open.level == id) open.lost = true;
            else Log(LevelEnd(id, "lose"));
        }

        static void OnOutOfMovesChosen(int id, OutOfMovesChoice choice)
        {
            Log(new Event("out_of_moves")
                .Add("level", id)
                .Add("attempt", open != null && open.level == id ? open.number : 0)
                .Add("choice", choice.ToString().ToLowerInvariant()));
            if (open == null || open.level != id) return;
            if (choice == OutOfMovesChoice.Undo) open.lost = false;
            else if (open.lost) EndAttempt("lose");
        }

        static void OnLevelExited(int id)
        {
            if (open != null && open.level == id) EndAttempt(open.lost ? "lose" : "quit");
        }

        static void OnToolUsed(ToolKind t)
        {
            Log(new Event("tool_used").Add("tool", t.ToString().ToLowerInvariant()).Add("level", LevelOrZero));
        }

        static void OnAdImpression(AdImpressionInfo a)
        {
            var e = new Event(FirebaseAnalytics.EventAdImpression)
                .Add(FirebaseAnalytics.ParameterAdPlatform, a.platform)
                .Add(FirebaseAnalytics.ParameterAdSource, a.network)
                .Add(FirebaseAnalytics.ParameterAdFormat, a.format)
                .Add(FirebaseAnalytics.ParameterAdUnitName, a.adUnit)
                .Add("placement", a.placement)
                .Add("precision", a.precision)
                .Add("level", LevelOrZero);
            if (a.revenue.HasValue)
                e.Add(FirebaseAnalytics.ParameterValue, a.revenue.Value).Add(FirebaseAnalytics.ParameterCurrency, "USD");
            Log(e);
        }

        static void OnCurrencyEarned(bool diamonds, int amount, string source)
        {
            Log(new Event(FirebaseAnalytics.EventEarnVirtualCurrency)
                .Add(FirebaseAnalytics.ParameterVirtualCurrencyName, diamonds ? "diamonds" : "coins")
                .Add(FirebaseAnalytics.ParameterValue, amount)
                .Add("earn_source", source)   // "source" is Firebase's campaign parameter
                .Add("level", LevelOrZero));
        }

        static void OnCurrencySpent(bool diamonds, int amount, string item)
        {
            Log(new Event(FirebaseAnalytics.EventSpendVirtualCurrency)
                .Add(FirebaseAnalytics.ParameterVirtualCurrencyName, diamonds ? "diamonds" : "coins")
                .Add(FirebaseAnalytics.ParameterValue, amount)
                .Add(FirebaseAnalytics.ParameterItemName, item)
                .Add("level", LevelOrZero));
        }

        /// "level_005": zero-padded so levels sort in order in reports.
        static string LevelName(int id) => "level_" + id.ToString("D3");

        // ------------------------------------------------------------ attempts

        /// level_end for level id. Closes the open attempt when it is that level's.
        static Event LevelEnd(int id, string result)
        {
            int number = 0, seconds = 0;
            if (open != null && open.level == id) { number = open.number; seconds = Mathf.RoundToInt(open.seconds); open = null; }
            ForgetSavedAttempt();
            return new Event(FirebaseAnalytics.EventLevelEnd)
                .Add(FirebaseAnalytics.ParameterLevelName, LevelName(id))
                .Add("level", id)
                .Add("attempt", number)
                .Add("result", result)
                .Add(FirebaseAnalytics.ParameterSuccess, result == "win" ? 1 : 0)
                .Add("duration_sec", seconds);
        }

        static void EndAttempt(string result) { if (open != null) Log(LevelEnd(open.level, result)); }

        static int NextAttemptNumber(int id)
        {
            try
            {
                int n = PlayerPrefs.GetInt(AttemptCountKey + id, 0) + 1;
                PlayerPrefs.SetInt(AttemptCountKey + id, n);
                return n;
            }
            catch (Exception e) { Debug.LogException(e); return 0; }
        }

        /// Called when the app goes to the background: if it is closed from there, the next launch sends the level_end.
        static void SaveOpenAttempt()
        {
            if (open == null) return;
            try
            {
                PlayerPrefs.SetString(OpenAttemptKey, $"{open.level}|{open.number}|{Mathf.RoundToInt(open.seconds)}|{(open.lost ? 1 : 0)}");
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void ForgetSavedAttempt()
        {
            try { if (PlayerPrefs.HasKey(OpenAttemptKey)) PlayerPrefs.DeleteKey(OpenAttemptKey); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// At launch: the attempt the app was closed in gets its level_end (quit, or lose if it was on Out of Moves).
        static void SendSavedAttempt()
        {
            try
            {
                var p = PlayerPrefs.GetString(OpenAttemptKey, "").Split('|');
                ForgetSavedAttempt();
                if (p.Length != 4 || !int.TryParse(p[0], out int id) || !int.TryParse(p[1], out int number)
                    || !int.TryParse(p[2], out int seconds)) return;
                open = new Attempt { level = id, number = number, seconds = seconds, lost = p[3] == "1" };
                EndAttempt(open.lost ? "lose" : "quit");
            }
            catch (Exception e) { Debug.LogException(e); open = null; }
        }

        /// Counts time in the open attempt (not while an ad shows or after out of moves) and saves it when the app
        /// goes to the background.
        sealed class AttemptClock : MonoBehaviour
        {
            public static void Create()
            {
                var go = new GameObject("[Analytics attempt clock]") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                go.AddComponent<AttemptClock>();
            }

            void Update()
            {
                if (open == null || open.lost || AdService.Showing) return;
                open.seconds += Mathf.Min(Time.unscaledDeltaTime, 0.25f);   // a long frame (app resumed) adds at most 0.25 s
            }

            void OnApplicationPause(bool paused)
            {
                if (paused) SaveOpenAttempt();
                else ForgetSavedAttempt();
            }

            void OnApplicationQuit() => SaveOpenAttempt();
        }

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
