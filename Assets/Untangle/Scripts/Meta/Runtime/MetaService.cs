using System;
using Untangle.Game;
using UnityEngine;

namespace Untangle.Meta
{
    /// Starts meta progression when the game starts and connects it to the game hooks (Scripts/Game/Hooks):
    ///   GameSignals -> stats for quests and achievements
    ///   ToolWallet  <- owned Undo / Hint / Eraser
    ///   AdService.NoAds <- "Remove ads" / Starter Pack (skips interstitials, hides the banner)
    /// If anything here fails, it logs and stays off: the hooks keep their defaults and the game plays as before.
    public static class MetaService
    {
        static MetaModel model;
        static readonly AttemptTracker attempt = new AttemptTracker();

        /// Null when meta is off (data missing or start-up failed). UI checks Available first.
        public static MetaModel Model => model;
        public static bool Available => model != null;

        /// Redraw signal for the meta UI (badges, screens). Raised after every change, already saved.
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { model = null; Changed = null; attempt.Start(-1); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            try
            {
                var catalog = MetaData.Load();
                var state = MetaSave.Load();
                model = new MetaModel(state, catalog, new GameWallet(), () => DateTime.Now);
                model.SeedSolvedLevels(Save.Data.completed);
                model.Changed += OnModelChanged;

                GameSignals.AttemptStarted += OnAttemptStarted;
                GameSignals.MoveCommitted += OnMoveCommitted;
                GameSignals.ToolUsed += OnToolUsed;
                GameSignals.LevelWon += OnLevelWon;
                ToolWallet.SetProvider(new Tools());
                AdService.NoAds = () => model != null && model.State.noAds;
                MetaSave.Store(model.State);
            }
            catch (Exception e)
            {
                Debug.LogError("[Untangle] Meta progression is off for this session: " + e);
                model = null;
            }
        }

        /// Picks today's quests if the date changed (call when a meta screen opens or the app resumes).
        public static void RefreshDay()
        {
            if (model == null) return;
            try { model.RefreshDay(Levels.Current); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void OnModelChanged()
        {
            MetaSave.Store(model.State);
            ToolWallet.NotifyChanged();
            AdService.RefreshBanner();   // Remove ads bought: banner goes away at once
            try { Changed?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ------------------------------------------------------------ game signals -> stats

        static void OnAttemptStarted(int level) => attempt.Start(level);

        static void OnMoveCommitted(int level, bool coveredCushion)
        {
            if (level == attempt.level && coveredCushion) attempt.wokeMochi = true;
        }

        static void OnToolUsed(ToolKind t)
        {
            if (t == ToolKind.Undo) attempt.usedUndo = true;
            if (t == ToolKind.Hint) { attempt.usedHint = true; model.RecordHint(Levels.Current); }
        }

        static void OnLevelWon(LevelWinInfo w)
        {
            bool same = w.level == attempt.level;
            model.RecordWin(new WinFacts
            {
                level = w.level, startCrossings = w.startCrossings, moveLimit = w.moveLimit, movesLeft = w.movesLeft,
                hasMochi = w.obstacles > 0,
                usedUndo = same && attempt.usedUndo, usedHint = same && attempt.usedHint, wokeMochi = same && attempt.wokeMochi,
            }, Levels.Current);
        }

        // ------------------------------------------------------------ owned tools for the game toolbar

        public static string RewardOf(ToolKind t) => t == ToolKind.Undo ? RewardType.Undo : t == ToolKind.Hint ? RewardType.Hint : RewardType.Eraser;

        sealed class Tools : ToolWallet.IProvider
        {
            public int Count(ToolKind t) => model?.Owned(RewardOf(t)) ?? 0;
            public bool TryUse(ToolKind t) => model != null && model.UseOwned(RewardOf(t));
        }
    }
}
