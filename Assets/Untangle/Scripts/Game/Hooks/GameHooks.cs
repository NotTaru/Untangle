using System;
using UnityEngine;

namespace Untangle.Game
{
    // The only places where the game talks to add-on systems (meta progression, analytics).
    // The game raises signals and asks optional questions; it never references the systems that listen.
    // With nobody listening, everything here does nothing and the game plays exactly as before.

    public enum ToolKind { Undo, Hint, Eraser }

    /// What the player picked on Out of Moves. Undo continues the attempt; Retry and Dismiss (X, tap outside, Back) restart it.
    public enum OutOfMovesChoice { Undo, Retry, Dismiss }

    public struct LevelWinInfo
    {
        public int level;
        public int startCrossings;   // crossings when the attempt started
        public int moveLimit;        // -1 = no limit
        public int movesLeft, movesUsed;
        public int obstacles;        // Mochi cushions on the board
        public bool firstClear;      // first time this level is won
    }

    /// One paid ad impression, as the ad SDK reports it. revenue is in USD; null when the SDK sent none.
    public struct AdImpressionInfo
    {
        public string platform;      // mediation SDK, e.g. "ironSource" (LevelPlay)
        public string network;       // network that served the ad
        public string format;        // interstitial, rewarded_video, banner ...
        public string adUnit;
        public string placement;
        public double? revenue;
        public string precision;
    }

    /// Facts the game reports. A listener that throws is logged and skipped: it can never stop gameplay.
    public static class GameSignals
    {
        /// A level attempt starts: level loaded, or restarted (Pause > Restart, Retry). Arg: level id.
        public static event Action<int> AttemptStarted;
        /// A move was committed. Args: level id, true when it covered a Mochi cushion that was clear before the move.
        public static event Action<int, bool> MoveCommitted;
        /// Undo, Hint or Eraser was used (paid, owned or free).
        public static event Action<ToolKind> ToolUsed;
        public static event Action<LevelWinInfo> LevelWon;
        /// Out of moves. Arg: level id.
        public static event Action<int> LevelLost;
        /// The player picked an option on Out of Moves. Args: level id, choice.
        public static event Action<int, OutOfMovesChoice> OutOfMovesChosen;
        /// The player left a level before finishing it (Pause > Home). Arg: level id.
        public static event Action<int> LevelExited;
        /// Coins or diamonds added. Args: diamonds?, amount, source (e.g. "first_win", "meta").
        public static event Action<bool, int, string> CurrencyEarned;
        /// Coins or diamonds spent. Args: diamonds?, amount, item (e.g. "undo", "meta_shop").
        public static event Action<bool, int, string> CurrencySpent;
        /// An ad was shown and the ad SDK reported its impression (with revenue when it has it).
        public static event Action<AdImpressionInfo> AdImpression;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AttemptStarted = null; MoveCommitted = null; ToolUsed = null; LevelWon = null; LevelLost = null;
            OutOfMovesChosen = null; LevelExited = null;
            CurrencyEarned = null; CurrencySpent = null; AdImpression = null;
        }

        internal static void RaiseAttemptStarted(int level) => Safe(AttemptStarted, d => ((Action<int>)d)(level));
        internal static void RaiseMoveCommitted(int level, bool coveredCushion) => Safe(MoveCommitted, d => ((Action<int, bool>)d)(level, coveredCushion));
        internal static void RaiseToolUsed(ToolKind t) => Safe(ToolUsed, d => ((Action<ToolKind>)d)(t));
        internal static void RaiseLevelWon(LevelWinInfo info) => Safe(LevelWon, d => ((Action<LevelWinInfo>)d)(info));
        internal static void RaiseLevelLost(int level) => Safe(LevelLost, d => ((Action<int>)d)(level));
        internal static void RaiseOutOfMovesChosen(int level, OutOfMovesChoice choice) => Safe(OutOfMovesChosen, d => ((Action<int, OutOfMovesChoice>)d)(level, choice));
        internal static void RaiseLevelExited(int level) => Safe(LevelExited, d => ((Action<int>)d)(level));
        internal static void RaiseCurrencyEarned(bool diamonds, int amount, string source) => Safe(CurrencyEarned, d => ((Action<bool, int, string>)d)(diamonds, amount, source));
        internal static void RaiseCurrencySpent(bool diamonds, int amount, string item) => Safe(CurrencySpent, d => ((Action<bool, int, string>)d)(diamonds, amount, item));
        internal static void RaiseAdImpression(AdImpressionInfo info) => Safe(AdImpression, d => ((Action<AdImpressionInfo>)d)(info));

        static void Safe(Delegate ev, Action<Delegate> call)
        {
            if (ev == null) return;
            foreach (var d in ev.GetInvocationList())
            {
                try { call(d); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }

    /// Undo / Hint / Eraser the player owns (bought in a shop). The game uses an owned tool before charging coins or
    /// diamonds. Default: nobody provides tools, so Count is 0 and the game charges as before.
    public static class ToolWallet
    {
        public interface IProvider
        {
            int Count(ToolKind t);
            bool TryUse(ToolKind t);
        }

        static IProvider provider;
        /// Raised when owned counts change, so the toolbar can redraw.
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { provider = null; Changed = null; }

        public static void SetProvider(IProvider p) { provider = p; NotifyChanged(); }

        public static int Count(ToolKind t)
        {
            if (provider == null) return 0;
            try { return Mathf.Max(0, provider.Count(t)); }
            catch (Exception e) { Debug.LogException(e); return 0; }
        }

        public static bool TryUse(ToolKind t)
        {
            if (provider == null) return false;
            try { return provider.TryUse(t); }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        public static void NotifyChanged()
        {
            try { Changed?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
