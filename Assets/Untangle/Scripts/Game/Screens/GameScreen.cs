using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using Untangle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// 04 · Gameplay. HUD, board frame, toolbar and eraser bars live in Prefabs/Screens/Gameplay.prefab.
    public class GameScreen : ScreenBase, IBoardHost
    {
        // ---- model
        LevelData data;
        Board model;
        BoardState state;
        Evaluation eval;
        int moveLimit, movesLeft, movesUsed, hintsUsed, optimal;
        int startCrossings, shownCrossings = -1;
        int attemptCrossings;   // real crossing count when the attempt started (startCrossings is clamped to 1 for the bar)
        bool busy, finished, eraserMode;
        int eraserPick = -1;
        float levelTime;   // seconds in this attempt (keeps running while Pause/other sheets are open); reset on load and retry

        class Snapshot { public BoardState state; public int movesLeft, movesUsed; public int yarn, partner; }
        readonly List<Snapshot> history = new List<Snapshot>();

        // ---- view (prefab references)
        [SerializeField] Button pause;
        [SerializeField] TMP_Text levelNumber, hintText;
        [SerializeField] CurrencyPill coinPill, diamondPill;
        [SerializeField] StatChip crossChip, movesChip;
        [SerializeField] RectTransform boardHolder;
        [SerializeField] BoardView board;
        [SerializeField] ToolButton undoBtn, hintBtn, eraserBtn;
        [SerializeField] RectTransform eraserBanner, eraserConfirm;
        [SerializeField] Button bannerCancel, confirmCancel, confirmErase;
        [SerializeField] TMP_Text confirmSub, confirmCost;
        const string DefaultHint = "Hold a yarn ball: green circles show where it can go.";
        string hintOverride;

        public int LevelId => data != null ? data.id : 0;
        public bool CanInteract => !busy && !finished && !app.SheetOpen && !OutOfMoves && !AdService.Showing;
        bool OutOfMoves => moveLimit >= 0 && movesLeft <= 0;
        public float LevelTime => levelTime;

        /// Called every frame by App while this screen is current. Clamped so a long frame (app resumed) doesn't add a big jump.
        public void Tick(float dt)
        {
            if (data == null || finished || AdService.Showing) return;
            float step = Mathf.Min(dt, 0.25f);
            levelTime += step;
            AdService.AddPlayTime(step);   // the interstitial clock runs across levels (AdService.InterstitialBreak)
        }
        public bool EraserMode => eraserMode;
        public Board Model => model;
        public BoardState State => state;

        public override void Init(App a)
        {
            base.Init(a);
            UI.Bind(pause, OpenPause);
            board.host = this;
            boardHolder.GetComponent<SizeWatcher>().changed = FitBoard;
            undoBtn.Init(Economy.UndoCost, () => Undo(false));
            hintBtn.Init(Economy.HintCost, () => Hint(false));
            eraserBtn.Init(Economy.EraserCost, ToggleEraser);
            UI.Bind(bannerCancel, () => SetEraser(false));
            UI.Bind(confirmCancel, () => SetEraser(false));
            UI.Bind(confirmErase, ConfirmErase);
            confirmCost.text = Economy.EraserCost.ToString();
            eraserBanner.gameObject.SetActive(false);
            eraserConfirm.gameObject.SetActive(false);
            Save.Changed += RefreshTools;
            ToolWallet.Changed += RefreshTools;
        }

        void OnDestroy() { Save.Changed -= RefreshTools; ToolWallet.Changed -= RefreshTools; }

        void FitBoard()
        {
            if (boardHolder == null || board == null) return;
            float avail = boardHolder.rect.height;
            float s = Mathf.Clamp(avail / BoardView.H, 0.6f, 1f);
            board.transform.localScale = Vector3.one * s;
            ((RectTransform)board.transform).anchoredPosition = new Vector2(0, -Mathf.Max(0, (avail - BoardView.H * s) * 0.15f));
        }

        // ================================================================= level lifecycle

        public void Load(int id)
        {
            data = Levels.Get(id);
            model = new Board(data);
            state = model.InitialState();
            // the editor writes the optimal length on save; solve only for levels saved without it
            if (data.meta != null && data.meta.optimal > 0) optimal = data.meta.optimal;
            else { var sol = Solver.Solve(model, state); optimal = sol.solved ? sol.path.Count : 1; }
            moveLimit = Progression.MoveLimit(data, optimal);
            movesLeft = moveLimit; movesUsed = 0; hintsUsed = 0;
            levelTime = 0;
            history.Clear();
            busy = false; finished = false; eraserMode = false; eraserPick = -1;
            levelNumber.text = id.ToString();
            board.Build(model, state);
            eval = model.Evaluate(state);
            startCrossings = Mathf.Max(1, eval.crossings); shownCrossings = -1;
            attemptCrossings = eval.crossings;
            SetEraser(false, false);
            SetHintText(null);
            UpdateHud(false);
            FitBoard();
            Feedback.Duck(false);
            GameSignals.RaiseAttemptStarted(id);
        }

        public override void OnShow()
        {
            coinPill.Refresh(false); diamondPill.Refresh(false);
            FitBoard();
            if (data != null && MechanicIntro.Has(data.intro) && !Save.Data.introsSeen.Contains(data.intro))
            {
                busy = true;
                DOVirtual.DelayedCall(0.45f, () => MechanicIntro.Show(data.intro, () =>
                {
                    Save.Data.introsSeen.Add(data.intro); Save.Commit(); busy = false;
                }));
            }
        }

        public override bool OnBack() { OpenPause(); return true; }

        void UpdateHud(bool animate)
        {
            crossChip.Set(eval.crossings.ToString(), eval.crossings == 0 ? StatChip.Tone.Success : StatChip.Tone.Danger, animate);
            // the count is the progress signal: a bar from the start count down to 0, and the change after each move
            crossChip.SetProgress(1f - eval.crossings / (float)startCrossings, animate);
            if (animate && shownCrossings >= 0) crossChip.Delta(eval.crossings - shownCrossings);
            shownCrossings = eval.crossings;
            if (moveLimit < 0) movesChip.Set("∞", StatChip.Tone.Neutral, false);
            else
            {
                var tone = movesLeft <= 1 ? StatChip.Tone.Danger : movesLeft == 2 ? StatChip.Tone.Warning : StatChip.Tone.Neutral;
                movesChip.Set(movesLeft.ToString(), tone, animate);
                if (animate && !finished && eval.crossings > 0) LowMovesWarning();
            }
            RefreshTools();
        }

        /// A22: amber pulse at 2 moves left, red pulse + shake + haptic at 1.
        void LowMovesWarning()
        {
            if (movesLeft == 2) { Tw.Pop(movesChip.rt, 1.1f, 0.35f); Feedback.Play(Cue.Warn, 0.6f); }
            else if (movesLeft == 1)
            {
                Feedback.Play(Cue.Warn, 0.9f, 1.12f);
                DOTween.Sequence().Append(Tw.Pop(movesChip.rt, 1.12f, 0.35f)).Append(Tw.Shake(movesChip.rt, 5, 3, 0.3f))
                    .AppendInterval(1f).Append(Tw.Pop(movesChip.rt, 1.12f, 0.35f));
                Feedback.Haptic("light");
            }
        }

        void RefreshTools()
        {
            if (undoBtn == null) return;
            if (eraserMode)
            {
                undoBtn.Set(ToolButton.State.Disabled); hintBtn.Set(ToolButton.State.Disabled); eraserBtn.Set(ToolButton.State.Active);
                return;
            }
            undoBtn.SetOwned(ToolWallet.Count(ToolKind.Undo));
            hintBtn.SetOwned(ToolWallet.Count(ToolKind.Hint));
            eraserBtn.SetOwned(ToolWallet.Count(ToolKind.Eraser));
            undoBtn.Set(!CanAfford(ToolKind.Undo) ? ToolButton.State.Unaffordable : history.Count == 0 ? ToolButton.State.Disabled : ToolButton.State.Default);
            hintBtn.Set(!CanAfford(ToolKind.Hint) ? ToolButton.State.Unaffordable : ToolButton.State.Default);
            eraserBtn.Set(!CanAfford(ToolKind.Eraser) ? ToolButton.State.Unaffordable : ToolButton.State.Default);
        }

        public void SetHintText(string text)
        {
            hintOverride = text;
            if (hintText != null && !eraserMode) hintText.text = text ?? DefaultHint;
        }

        // ================================================================= moves

        public void OnYarnTouched(int yarn)
        {
            if (board.HintVisible) board.ClearHint();
        }

        /// Nov 4: the first refused drop ever explains the rule (wires can't pass through a yarn ball) with a popup.
        public void OnMoveRefused(MoveResult r)
        {
            string why = r.Reason();
            if (why != null)
                DOVirtual.DelayedCall(2.5f, () => { if (hintOverride == why) SetHintText(null); });
            bool layout = r.fail == MoveFail.WireThroughYarn || r.fail == MoveFail.WireOverlap;
            if (!layout || Save.Data.introsSeen.Contains(MechanicIntro.BlockedRule)) return;
            Save.Data.introsSeen.Add(MechanicIntro.BlockedRule); Save.Commit();
            busy = true;
            DOVirtual.DelayedCall(0.7f, () => MechanicIntro.Show(MechanicIntro.BlockedRule, () => busy = false));
        }

        public void CommitMove(MoveResult r, bool tapped)
        {
            history.Add(new Snapshot { state = state, movesLeft = movesLeft, movesUsed = movesUsed, yarn = r.yarn, partner = r.partner });
            state = r.next;
            movesUsed++;
            if (moveLimit >= 0) movesLeft--;
            busy = true;
            var coveredBefore = eval.obstacleDisturbed;
            DOVirtual.DelayedCall(tapped ? 0.55f : 0.18f, () =>
            {
                eval = model.Evaluate(state);
                GameSignals.RaiseMoveCommitted(data.id, CoveredClearCushion(coveredBefore, eval.obstacleDisturbed));
                board.Render(state, eval, true);
                foreach (int u in r.unlockedYarns) { board.Fx.Sparkles(board.Yarn(u).home, Palette.Pink, 6, 26f); Feedback.Play(Cue.Unlock, at: board.Yarn(u).transform.position); }
                if (r.pressedSwitch >= 0) Feedback.Play(Cue.Click, at: board.Slot(r.pressedSwitch).transform.position);
                if (r.fellAsleep.Count > 0) Feedback.Play(Cue.Yawn, at: board.Yarn(r.fellAsleep[0]).transform.position);
                UpdateHud(true);
                busy = false;
                AfterMove();
            });
        }

        /// True when a cushion that was clear before the move has a wire on it now (Mochi wakes up: "mrrp?").
        static bool CoveredClearCushion(bool[] before, bool[] after)
        {
            if (before == null || after == null) return false;
            for (int o = 0; o < after.Length && o < before.Length; o++) if (after[o] && !before[o]) return true;
            return false;
        }

        void AfterMove()
        {
            if (eval.crossings == 0) { Win(); return; }
            if (moveLimit >= 0 && movesLeft <= 0) { busy = true; DOVirtual.DelayedCall(0.5f, () => { busy = false; Lose(); }); }
        }

        // ================================================================= tools

        int CostOf(ToolKind t) => t == ToolKind.Undo ? Economy.UndoCost : t == ToolKind.Hint ? Economy.HintCost : Economy.EraserCost;
        static bool PaysDiamonds(ToolKind t) => t == ToolKind.Eraser;

        /// Owned tools (Shop packs) count as affordable.
        bool CanAfford(ToolKind t) =>
            ToolWallet.Count(t) > 0 || (PaysDiamonds(t) ? Save.Data.diamonds : Save.Data.coins) >= CostOf(t);

        /// Uses an owned tool if there is one, otherwise charges coins/diamonds. usedOwned tells which happened.
        bool Pay(ToolKind tool, ToolButton btn, string what, out bool usedOwned)
        {
            usedOwned = ToolWallet.TryUse(tool);
            if (usedOwned) { Tw.Pop(btn.rt, 1.12f, 0.25f); RefreshTools(); return true; }
            return Pay(PaysDiamonds(tool), CostOf(tool), btn, what);
        }

        bool Pay(bool diamond, int cost, ToolButton btn, string what)
        {
            if (!Save.Spend(diamond, cost, what.ToLowerInvariant()))
            {
                btn.Shake(); Feedback.Play(Cue.Bonk, 0.6f);
                (diamond ? diamondPill : coinPill).Bump();
                DOVirtual.DelayedCall(0.25f, () => { if (diamond) Shop.OpenDiamonds(what, cost); else Shop.NeedCoins(what, cost); });
                return false;
            }
            app.SpendFx(diamond ? diamondPill : coinPill, btn.rt, cost);
            return true;
        }

        /// A11: rewind the last move. Free when called from the Out-of-moves hint path.
        public void Undo(bool free)
        {
            if (busy || eraserMode) return;
            if (history.Count == 0) { app.Toast("Nothing to undo yet"); return; }
            if (!free && !Pay(ToolKind.Undo, undoBtn, "Undo", out _)) return;
            GameSignals.RaiseToolUsed(ToolKind.Undo);
            board.Deselect(); board.ClearHint();
            var snap = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            busy = true;
            if (finished) finished = false;
            Feedback.Duck(false);
            Feedback.Play(Cue.Rewind);
            float d = 0.84f;
            board.Yarn(snap.yarn).ArcTo(BoardView.ToUI(model.YarnPos(snap.state, snap.yarn)), d, 30f, 1.12f);
            if (snap.partner >= 0) board.Yarn(snap.partner).ArcTo(BoardView.ToUI(model.YarnPos(snap.state, snap.partner)), d, 30f, 1.12f);
            board.FollowWires(d + 0.05f);
            DOVirtual.DelayedCall(d, () =>
            {
                state = snap.state; movesLeft = snap.movesLeft; movesUsed = snap.movesUsed;
                eval = model.Evaluate(state);
                board.Render(state, eval, true);
                UpdateHud(true);
                busy = false;
            });
        }

        /// A10: highlight the next optimal move (found by the solver from the current position).
        public void Hint(bool afterUndo)
        {
            if (busy || eraserMode || finished) return;
            int depth = moveLimit >= 0 ? Mathf.Max(1, movesLeft) : Solver.MaxDepth;
            var sol = Solver.Solve(model, state, Mathf.Min(depth, Solver.MaxDepth));
            if (!sol.solved || sol.path.Count == 0)
            {
                app.Toast(history.Count > 0 ? "No way out from here. Try Undo or Restart." : "No hint available");
                return;
            }
            if (!Pay(ToolKind.Hint, hintBtn, "Hint", out _)) return;
            hintsUsed++;
            GameSignals.RaiseToolUsed(ToolKind.Hint);
            var m = sol.path[0];
            var r = model.TryMove(state, m.yarn, m.slot);
            Feedback.Play(Cue.Chime);
            DOVirtual.DelayedCall(0.45f, () => board.ShowHint(m.yarn, m.slot, r.partnerSlot));
        }

        void ToggleEraser()
        {
            if (busy || finished) return;
            if (eraserMode) { SetEraser(false); return; }
            if (!CanAfford(ToolKind.Eraser))
            {
                eraserBtn.Shake(); diamondPill.Bump(); Feedback.Play(Cue.Bonk, 0.6f);
                DOVirtual.DelayedCall(0.25f, () => Shop.OpenDiamonds("Eraser", Economy.EraserCost));
                return;
            }
            SetEraser(true);
        }

        void SetEraser(bool on, bool animate = true)
        {
            eraserMode = on; eraserPick = -1;
            board.Deselect(); board.ClearHint();
            board.SetEraserMode(on, state);
            board.SetMarkersVisible(true);
            ShowBar(eraserBanner, on, animate);
            ShowBar(eraserConfirm, false, animate);
            hintText.gameObject.SetActive(!on);
            if (!on) SetHintText(hintOverride);
            RefreshTools();
        }

        void ShowBar(RectTransform bar, bool on, bool animate)
        {
            if (bar.gameObject.activeSelf == on) return;
            bar.DOKill();
            if (!animate) { bar.gameObject.SetActive(on); bar.localScale = Vector3.one; return; }
            if (on) { bar.gameObject.SetActive(true); bar.localScale = new Vector3(1, 0.6f, 1); UI.Group(bar.gameObject).alpha = 0; bar.DOScale(1f, 0.3f).SetEase(Ease.OutBack); Tw.Fade(UI.Group(bar.gameObject), 1, 0.2f); }
            else { Tw.Fade(UI.Group(bar.gameObject), 0, 0.2f).OnComplete(() => bar.gameObject.SetActive(false)); }
        }

        public void OnEraserPick(int yarn)
        {
            if (!model.CanErase(state, yarn)) { board.Yarn(yarn).Wiggle(); return; }
            eraserPick = yarn;
            board.SetEraserSelection(yarn, state);
            var after = model.Erase(state, yarn);
            int before = eval.crossings, now = model.Crossings(after);
            board.ShowTooltip(board.Yarn(yarn).home + new Vector2(0, 46), $"{before} → {now} crossings");
            int wiresGoing = 0; foreach (var _ in model.IncidentWires(yarn)) wiresGoing++;
            confirmSub.text = wiresGoing == 1 ? "1 wire goes too" : $"{wiresGoing} wires go too";
            ShowBar(eraserBanner, false, true);
            ShowBar(eraserConfirm, true, true);
        }

        void ConfirmErase()
        {
            if (eraserPick < 0) return;
            if (!Pay(ToolKind.Eraser, eraserBtn, "Eraser", out bool ownedEraser)) return;
            GameSignals.RaiseToolUsed(ToolKind.Eraser);
            int y = eraserPick;
            var next = model.Erase(state, y);
            var yv = board.Yarn(y);
            Feedback.Play(Cue.Poof, at: yv.transform.position);
            board.HideTooltip();
            yv.SetEraserTarget(false);
            board.Fx.YarnBits(yv.home, Palette.Hex(ColorHex(model.yarnColor[y])));
            yv.Poof();
            state = next;
            history.Clear();          // erased yarn cannot be undone
            eraserMode = false;
            SetEraser(false);
            busy = true;
            DOVirtual.DelayedCall(0.4f, () =>
            {
                eval = model.Evaluate(state);
                board.Render(state, eval, true);
                UpdateHud(true);
                busy = false;
                if (ownedEraser) app.Toast("Yarn erased", "icon_eraser");
                else app.Toast("Yarn erased · -" + Economy.EraserCost, "icon_diamond");
                if (eval.crossings == 0) Win();   // allowed: the player paid for it
            });
        }

        static string ColorHex(string c) => c == "Mint" ? "7FDCC4" : c == "Lavender" ? "B9A6F2" : c == "Butter" ? "FFD36E" : "FF9EBB";

        /// A13: Restart from Pause (free). Balls fly home one after another.
        public void Restart()
        {
            board.Deselect(); board.ClearHint();
            if (eraserMode) SetEraser(false);
            var start = model.InitialState();
            busy = true; finished = false;
            levelTime = 0;
            Feedback.Duck(false);
            Feedback.Play(Cue.Rewind);
            float t = 0;
            for (int i = 0; i < model.YarnCount; i++)
            {
                var yv = board.Yarn(i);
                var to = BoardView.ToUI(model.YarnPos(start, i));
                if (!yv.gameObject.activeSelf) { yv.Revive(); yv.Rt.anchoredPosition = to; yv.transform.localScale = Vector3.zero; yv.transform.DOScale(1f, 0.4f).SetDelay(t).SetEase(Ease.OutBack); }
                else if (Vector2.Distance(yv.Rt.anchoredPosition, to) > 1f) { int k = i; DOVirtual.DelayedCall(t, () => board.Yarn(k).ArcTo(to, 0.81f, 26f, 1.12f)); t += 0.125f; }
            }
            board.FollowWires(t + 0.9f);
            DOVirtual.DelayedCall(t + 0.85f, () =>
            {
                state = start; movesLeft = moveLimit; movesUsed = 0; history.Clear();
                eval = model.Evaluate(state);
                board.Build(model, state);   // reset faces, slots, threads cleanly
                shownCrossings = -1;          // no "+N" flyout for a restart
                attemptCrossings = eval.crossings;
                UpdateHud(true);
                busy = false;
                GameSignals.RaiseAttemptStarted(data.id);
            });
        }

        // ================================================================= results

        void Win()
        {
            finished = true; busy = true;
            board.Deselect(); board.ClearHint();
            board.Render(state, eval, true, true);
            Feedback.Duck(true);
            Feedback.Play(Cue.Win); Feedback.Haptic("success");
            bool first = !Save.Data.rewarded.Contains(data.id);
            if (!Save.Data.completed.Contains(data.id)) Save.Data.completed.Add(data.id);
            if (first) { Save.Data.rewarded.Add(data.id); }
            Save.Commit();
            GameSignals.RaiseLevelWon(new LevelWinInfo
            {
                level = data.id, startCrossings = attemptCrossings, moveLimit = moveLimit, movesLeft = movesLeft,
                movesUsed = movesUsed, obstacles = model.obstacles.Length, firstClear = first,
            });
            DOVirtual.DelayedCall(0.9f, () => { busy = false; ShowWin(first); });
        }

        void ShowWin(bool reward)
        {
            int id = data.id;
            var s = app.OpenSheet(app.Prefabs.win);
            Confetti(s.confettiRoot);
            Feedback.Play(Cue.Confetti);
            s.mochi.DOLocalRotate(new Vector3(0, 0, 5), 0.5f).From(new Vector3(0, 0, -5)).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
            s.subtitle.text = $"Level {id} complete · Mochi is purring";
            s.reward.SetActive(reward);
            if (reward)
            {
                s.rewardAmount.text = "+" + Economy.FirstWinCoins;
                DOVirtual.DelayedCall(0.7f, () => FlyCoins(s.rewardCoin));
            }
            s.movesValue.text = moveLimit >= 0 ? $"{movesUsed} / {moveLimit}" : movesUsed.ToString();
            s.hintsValue.text = hintsUsed.ToString();
            // Next and Replay are ad breaks; the first tap wins, so a double tap can't skip past an interstitial that's starting
            bool leaving = false;
            s.next.Bind(() =>
            {
                if (leaving || AdService.Showing) return;
                leaving = true;
                AdService.InterstitialBreak("level_complete", id, () => NextLevel(id));
            });
            s.replay.Bind(() =>
            {
                if (leaving || AdService.Showing) return;
                leaving = true;
                AdService.InterstitialBreak("replay_after_win", id, () => { app.CloseAllSheets(false); Load(id); });
            });
            s.Sheet.onDismiss = () => { };   // Back/Escape can't close the win sheet: it would leave the player stuck on a finished board
        }

        void FlyCoins(RectTransform from)
        {
            if (from == null) return;
            for (int i = 0; i < 6; i++)
            {
                var c = UI.Icon(app.Overlay, "Coin", "icon_coin", 22);
                var rt = c.rectTransform; rt.position = from.position;
                var target = coinPill.IconPos;
                rt.DOMove(target, 0.6f).SetDelay(i * 0.06f).SetEase(Ease.InOutCubic).OnComplete(() => { Destroy(rt.gameObject); });
            }
            DOVirtual.DelayedCall(0.6f, () => { Save.Earn(false, Economy.FirstWinCoins, "first_win"); coinPill.Bump(); Feedback.Play(Cue.Coin); });
        }

        static void Destroy(GameObject go) => UnityEngine.Object.Destroy(go);

        void Confetti(RectTransform parent)
        {
            Color[] cols = { Palette.Pink, Palette.Mint, Palette.Coin, Palette.WireNormal, Palette.Diamond };
            for (int i = 0; i < 36; i++)
            {
                var img = UI.Img(parent, "Confetti", Art.Get(i % 3 == 0 ? "ui_sparkle" : "ui_confetti"), cols[i % cols.Length], 12, 12);
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.75f);
                rt.anchoredPosition = new Vector2(UnityEngine.Random.Range(-40f, 40f), 0);
                var to = new Vector2(UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-60f, 220f));
                float d = UnityEngine.Random.Range(0.9f, 1.6f);
                DOTween.Sequence().Append(Tw.Anchor(rt, to, d * 0.5f).SetEase(Ease.OutCubic))
                    .Append(Tw.Anchor(rt, to + new Vector2(UnityEngine.Random.Range(-30f, 30f), -400f), d).SetEase(Ease.InQuad))
                    .Join(rt.DOLocalRotate(new Vector3(0, 0, UnityEngine.Random.Range(-360f, 360f)), d * 1.5f, RotateMode.FastBeyond360).SetRelative())
                    .Insert(d, Tw.Fade(img, 0, d * 0.5f))
                    .OnComplete(() => { if (rt) Destroy(rt.gameObject); });
            }
        }

        void NextLevel(int id)
        {
            app.CloseAllSheets(true);
            app.LevelSelect.PlayUnlockAfterWin(id);
            app.Show(app.LevelSelect, Transition.Dissolve);
        }

        void Lose()
        {
            if (finished) return;
            Feedback.Duck(true);
            Feedback.Play(Cue.Lose); Feedback.Haptic("error");
            GameSignals.RaiseLevelLost(data.id);
            Tw.Shake(movesChip.rt, 5, 3, 0.3f);
            var s = app.OpenSheet(app.Prefabs.outOfMoves);
            s.mochi.DOLocalRotate(new Vector3(0, 0, -6), 0.6f).SetEase(Ease.OutCubic);
            s.line.text = $"{eval.crossings} crossing{(eval.crossings == 1 ? "" : "s")} still tangled";
            s.undoCost.text = Economy.UndoCost.ToString();
            var sheet = s.Sheet;
            s.undo.Bind(() => UndoFromLose(sheet));
            s.retry.Bind(() => RetryFromLose(sheet, OutOfMovesChoice.Retry));
            // X, tap outside and Back can't just close the sheet (that left the player on a board with 0 moves): they retry.
            sheet.onDismiss = () => RetryFromLose(sheet, OutOfMovesChoice.Dismiss);
        }

        void UndoFromLose(SheetView s)
        {
            if (s.Closing) return;   // second tap while the sheet is already closing
            if (history.Count == 0) { app.Toast("Nothing to undo · try Retry"); return; }
            // not enough coins: open the coin sheet on top and keep Out of Moves underneath
            if (!CanAfford(ToolKind.Undo)) { Shop.NeedCoins("Undo", Economy.UndoCost); return; }
            s.onDismiss = null; s.Close();
            GameSignals.RaiseOutOfMovesChosen(data.id, OutOfMovesChoice.Undo);
            Undo(false);
        }

        /// Retry level, X, tap outside or Back on Out of moves.
        void RetryFromLose(SheetView s, OutOfMovesChoice how)
        {
            if (s.Closing) return;   // double tap on Retry / X / outside: only the first one counts
            s.onDismiss = null; s.Close();
            GameSignals.RaiseOutOfMovesChosen(data.id, how);
            RestartWithAdCheck("retry_out_of_moves");
        }

        /// Restarts the level, after an interstitial when AdService.InterstitialBreak's rule allows one.
        /// Used by Out of moves (Retry, X, tap outside, Back) and Pause > Restart level.
        void RestartWithAdCheck(string placement)
        {
            Debug.Log($"[Untangle] Restart · {placement} · {levelTime:0.0}s in level");
            busy = true;
            AdService.InterstitialBreak(placement, data.id, () => { busy = false; Restart(); });
        }

        void OpenPause()
        {
            // busy covers the half-second between the last move and Out of moves, so Pause can't open underneath it
            if (finished || busy || app.SheetOpen || OutOfMoves || AdService.Showing) return;
            board.Deselect();
            var s = app.OpenSheet(app.Prefabs.pause);
            s.line.text = moveLimit >= 0 ? $"Level {data.id} · {movesLeft} moves left" : $"Level {data.id} · no move limit";
            // Restart from Pause is an ad break like Out of moves. busy blocks the board during the sheet's exit.
            var sheet = s.Sheet;
            s.restart.Bind(() => { if (sheet.Closing) return; sheet.Close(); busy = true; DOVirtual.DelayedCall(0.3f, () => RestartWithAdCheck("restart_from_pause")); });
            // A34 · Pause › Home: the sheet drops out, then gameplay pushes right while Home slides in from the left.
            // Progress isn't saved, the level timer resets. It's an ad break (the interstitial clock doesn't reset, so
            // leaving to Home can't dodge an ad). A second tap while closing is ignored.
            s.levelSelect.Bind(() =>
            {
                if (sheet.Closing) return;
                int id = data.id;
                GameSignals.RaiseLevelExited(id);
                busy = true; levelTime = 0;
                sheet.Close();
                DOVirtual.DelayedCall(0.3f, () => AdService.InterstitialBreak("pause_home", id, () => { busy = false; app.Show(app.Home, Transition.PushRight); }));
            });
        }
    }
}
