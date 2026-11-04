using System;
using System.Collections.Generic;
using DG.Tweening;
using Untangle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Calls back when the RectTransform is resized (used to fit the board on short screens).
    public class SizeWatcher : MonoBehaviour
    {
        public Action changed;
        void OnRectTransformDimensionsChange() => changed?.Invoke();
    }

    public class StatChip
    {
        public enum Tone { Neutral, Danger, Success, Warning }
        public RectTransform rt; Image bg; Text label, value; Tone tone = (Tone)(-1);

        public static StatChip Create(Transform parent, string label, float x, float y)
        {
            var c = new StatChip();
            var edge = UI.Round(parent, label, Palette.Border, 20);
            c.rt = UI.Top(edge.rectTransform, x, y, 165, 73);
            c.bg = UI.Round(c.rt, "Face", Color.white, 20); UI.Stretch(c.bg.rectTransform, 0, 0, 0, 3);
            c.label = UI.Txt(c.bg.transform, label.ToUpperInvariant(), 11, Palette.TextSoft, Fonts.Heavy);
            c.label.rectTransform.anchoredPosition = new Vector2(0, 17);
            c.value = UI.Txt(c.bg.transform, "0", 30, Palette.Text, Fonts.Title);
            c.value.rectTransform.anchoredPosition = new Vector2(0, -8);
            return c;
        }

        Image barFill; RectTransform barRt; const float BarW = 120f;

        /// Nov 4: progress toward 0 crossings, so the player can see they are getting closer (1 = solved).
        public void SetProgress(float p, bool animate)
        {
            if (barFill == null)
            {
                var track = UI.Round(bg.transform, "Progress", Palette.Hex("F6E8E1"), 3);
                var trt = track.rectTransform; trt.sizeDelta = new Vector2(BarW, 6); trt.anchoredPosition = new Vector2(0, -27);
                barFill = UI.Round(track.transform, "Fill", Palette.WireSolved, 3);
                barRt = barFill.rectTransform; barRt.anchorMin = barRt.anchorMax = barRt.pivot = new Vector2(0, 0.5f);
                barRt.anchoredPosition = Vector2.zero; barRt.sizeDelta = new Vector2(0, 6);
                value.rectTransform.anchoredPosition = new Vector2(0, -5);
            }
            p = Mathf.Clamp01(p);
            var size = new Vector2(Mathf.Max(6f, BarW * p), 6);
            barRt.DOKill();
            barFill.enabled = p > 0.001f;
            if (animate) barRt.DOSizeDelta(size, 0.35f).SetEase(Ease.OutCubic); else barRt.sizeDelta = size;
        }

        /// "-2" in green when a move removed crossings, "+1" in red when it added some. Floats up and fades.
        public void Delta(int d)
        {
            if (d == 0) return;
            var t = UI.Txt(rt, d < 0 ? "-" + (-d) : "+" + d, 22, d < 0 ? Palette.WireSolved : Palette.WireRed, Fonts.Title);
            var trt = t.rectTransform; trt.anchoredPosition = new Vector2(52, -2);
            trt.localScale = Vector3.one * 0.6f;
            DOTween.Sequence().Append(trt.DOScale(1f, 0.15f).SetEase(Ease.OutBack))
                .Join(Tw.Anchor(trt, new Vector2(52, 16), 0.7f).SetEase(Ease.OutCubic))
                .Insert(0.45f, Tw.Fade(t, 0f, 0.35f))
                .OnComplete(() => { if (t) UnityEngine.Object.Destroy(t.gameObject); });
        }

        public void Set(string v, Tone t, bool bounce)
        {
            bool changed = value.text != v;
            value.text = v;
            if (t != tone)
            {
                tone = t;
                Color fg = t == Tone.Danger ? Palette.WireRed : t == Tone.Success ? Palette.WireSolved : t == Tone.Warning ? Palette.Amber : Palette.Text;
                Color back = t == Tone.Danger ? Palette.Hex("FFF0F2") : t == Tone.Success ? Palette.Hex("EAFBF1") : t == Tone.Warning ? Palette.Hex("FFF6E5") : Color.white;
                Tw.Tint(value, fg, 0.15f); Tw.Tint(bg, back, 0.15f);
            }
            if (bounce && changed) Tw.Pop(value.rectTransform, 1.1f, 0.3f);
        }
    }

    public class ToolButton
    {
        public RectTransform rt; Image circle, icon, badge; Text price, label; Image badgeIcon;
        public bool diamond; public int cost;
        public enum State { Default, Active, Unaffordable, Disabled }
        public State state;

        public static ToolButton Create(Transform parent, string name, string iconName, bool diamond, int cost, float x, Action onClick)
        {
            var t = new ToolButton { diamond = diamond, cost = cost };
            t.rt = UI.Rect(parent, "Tool · " + name);
            t.rt.anchorMin = t.rt.anchorMax = new Vector2(0, 1); t.rt.pivot = new Vector2(0.5f, 1);
            t.rt.sizeDelta = new Vector2(64, 91); t.rt.anchoredPosition = new Vector2(x + 32, 0);
            var shadow = UI.Circle(t.rt, "Shadow", Palette.Border, 64, true);
            shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = new Vector2(0.5f, 1); shadow.rectTransform.anchoredPosition = new Vector2(0, -34);
            t.circle = UI.Circle(shadow.transform, "Face", Color.white, 64);
            t.circle.rectTransform.anchoredPosition = new Vector2(0, 2); t.circle.rectTransform.sizeDelta = new Vector2(64, 61);
            t.icon = UI.Icon(t.circle.transform, "Icon", iconName, 28);
            t.badge = UI.Round(t.rt, "Price", diamond ? Palette.Diamond : Palette.Coin, 10);
            var brt = t.badge.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1); brt.sizeDelta = new Vector2(48, 20); brt.anchoredPosition = new Vector2(0, -64);
            t.badgeIcon = UI.Icon(brt, "Icon", diamond ? "icon_diamond" : "icon_coin", 13); t.badgeIcon.rectTransform.anchoredPosition = new Vector2(-12, 0);
            t.price = UI.Txt(brt, cost.ToString(), 12, Palette.Text, Fonts.Title); t.price.rectTransform.anchoredPosition = new Vector2(7, 0);
            t.label = UI.Txt(t.rt, name, 12, Palette.TextSoft, Fonts.Heavy); t.label.rectTransform.anchorMin = t.label.rectTransform.anchorMax = new Vector2(0.5f, 1);
            t.label.rectTransform.anchoredPosition = new Vector2(0, -84);
            UI.Button(shadow, onClick);
            return t;
        }

        public void Set(State s)
        {
            state = s;
            circle.color = s == State.Active ? Palette.Hex("FFE3E8") : Color.white;
            icon.color = new Color(1, 1, 1, s == State.Unaffordable || s == State.Disabled ? 0.4f : 1f);
            bool poor = s == State.Unaffordable;
            badge.color = poor ? Palette.Hex("E6DCD5") : s == State.Active ? Palette.WireRed : (diamond ? Palette.Diamond : Palette.Coin);
            badgeIcon.sprite = Art.Get(poor ? "icon_lock" : diamond ? "icon_diamond" : "icon_coin");
            price.color = s == State.Active ? Color.white : Palette.Text;
            label.color = new Color(Palette.TextSoft.r, Palette.TextSoft.g, Palette.TextSoft.b, poor || s == State.Disabled ? 0.5f : 1f);
            UI.Group(rt.gameObject).alpha = s == State.Disabled ? 0.5f : 1f;
        }

        public void Shake() { Tw.Shake(rt, 6, 3, 0.3f); Feedback.Haptic("error"); }
    }

    public class GameScreen : ScreenBase, IBoardHost
    {
        // ---- model
        LevelData data;
        Board model;
        BoardState state;
        Evaluation eval;
        int moveLimit, movesLeft, movesUsed, hintsUsed, optimal;
        int startCrossings, shownCrossings = -1;
        bool busy, finished, eraserMode;
        int eraserPick = -1;
        float levelTime;   // seconds in this attempt (keeps running while Pause/other sheets are open); reset on load and retry

        class Snapshot { public BoardState state; public int movesLeft, movesUsed; public int yarn, partner; }
        readonly List<Snapshot> history = new List<Snapshot>();

        // ---- view
        BoardView board;
        RectTransform boardHolder;
        Text levelNumber, hintText;
        StatChip crossChip, movesChip;
        CurrencyPill coinPill, diamondPill;
        ToolButton undoBtn, hintBtn, eraserBtn;
        RectTransform eraserBanner, eraserConfirm;
        Text confirmSub;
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
            levelTime += Mathf.Min(dt, 0.25f);
        }
        public bool EraserMode => eraserMode;
        public Board Model => model;
        public BoardState State => state;

        public override void Init(App a, RectTransform r)
        {
            base.Init(a, r);
            UI.Deco(root);
            var pause = UI.IconButton(root, "icon_pause", OpenPause, 48, "Pause");
            UI.Top((RectTransform)pause.transform, 24, 16, 48, 48);
            var lt = UI.Txt(root, "LEVEL", 11, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleLeft);
            UI.Top(lt.rectTransform, 84, 12, 60, 15);
            levelNumber = UI.Txt(root, "12", 26, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft);
            UI.Top(levelNumber.rectTransform, 84, 27, 80, 31);
            coinPill = CurrencyPill.Create(root, false, 174, 22);
            diamondPill = CurrencyPill.Create(root, true, 268, 22);

            crossChip = StatChip.Create(root, "Crossings", 24, 80);
            movesChip = StatChip.Create(root, "Moves left", 201, 80);

            boardHolder = UI.Rect(root, "BoardHolder");
            boardHolder.anchorMin = new Vector2(0, 0); boardHolder.anchorMax = new Vector2(1, 1);
            boardHolder.offsetMin = new Vector2(0, 210); boardHolder.offsetMax = new Vector2(0, -158);
            board = BoardView.Create(boardHolder, this);
            var brt = (RectTransform)board.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1); brt.pivot = new Vector2(0.5f, 1); brt.anchoredPosition = Vector2.zero;
            boardHolder.gameObject.AddComponent<SizeWatcher>().changed = FitBoard;

            hintText = UI.Txt(root, DefaultHint, 14, Palette.TextSoft, Fonts.Body);
            UI.Bottom(hintText.rectTransform, 24, 622, 342, 19, 810);
            UI.Wrap(hintText, 342);

            var toolbar = UI.Rect(root, "Toolbar");
            UI.Bottom(toolbar, 55, 680, 280, 91, 810);
            undoBtn = ToolButton.Create(toolbar, "Undo", "icon_undo", false, Economy.UndoCost, 0, () => Undo(false));
            hintBtn = ToolButton.Create(toolbar, "Hint", "icon_hint", false, Economy.HintCost, 108, () => Hint(false));
            eraserBtn = ToolButton.Create(toolbar, "Eraser", "icon_eraser", true, Economy.EraserCost, 216, ToggleEraser);

            BuildEraserBars();
            Save.Changed += RefreshTools;
        }

        void FitBoard()
        {
            if (boardHolder == null || board == null) return;
            float avail = boardHolder.rect.height;
            float s = Mathf.Clamp(avail / BoardView.H, 0.6f, 1f);
            board.transform.localScale = Vector3.one * s;
            ((RectTransform)board.transform).anchoredPosition = new Vector2(0, -Mathf.Max(0, (avail - BoardView.H * s) * 0.15f));
        }

        void BuildEraserBars()
        {
            // banner: "Tap a yarn ball to erase it"  [Cancel]
            var banner = UI.Round(root, "Eraser banner", Palette.Hex("FFF0F2"), 18, true);
            eraserBanner = UI.Bottom(banner.rectTransform, 24, 612, 342, 54, 810);
            var bi = UI.Icon(eraserBanner, "Icon", "icon_eraser", 24); bi.rectTransform.anchorMin = bi.rectTransform.anchorMax = new Vector2(0, 0.5f); bi.rectTransform.anchoredPosition = new Vector2(26, 0);
            var bt = UI.Txt(eraserBanner, "Tap a yarn ball to erase it", 15, Palette.Text, Fonts.Heavy, TextAnchor.MiddleLeft);
            bt.rectTransform.anchorMin = bt.rectTransform.anchorMax = new Vector2(0, 0.5f); bt.rectTransform.pivot = new Vector2(0, 0.5f); bt.rectTransform.anchoredPosition = new Vector2(48, 0); bt.rectTransform.sizeDelta = new Vector2(210, 30);
            SmallButton(eraserBanner, "Cancel", false, -49, 70, () => SetEraser(false));
            eraserBanner.gameObject.SetActive(false);

            var confirm = UI.Round(root, "Eraser confirm bar", Color.white, 18, true);
            eraserConfirm = UI.Bottom(confirm.rectTransform, 24, 612, 342, 55, 810);
            var c1 = UI.Txt(eraserConfirm, "Erase this yarn?", 15, Palette.Text, Fonts.Heavy, TextAnchor.UpperLeft);
            c1.rectTransform.anchorMin = c1.rectTransform.anchorMax = new Vector2(0, 0.5f); c1.rectTransform.pivot = new Vector2(0, 0.5f); c1.rectTransform.anchoredPosition = new Vector2(14, 8); c1.rectTransform.sizeDelta = new Vector2(130, 20);
            confirmSub = UI.Txt(eraserConfirm, "2 wires go too", 12, Palette.TextSoft, Fonts.Body, TextAnchor.UpperLeft);
            confirmSub.rectTransform.anchorMin = confirmSub.rectTransform.anchorMax = new Vector2(0, 0.5f); confirmSub.rectTransform.pivot = new Vector2(0, 0.5f); confirmSub.rectTransform.anchoredPosition = new Vector2(14, -10); confirmSub.rectTransform.sizeDelta = new Vector2(130, 18);
            SmallButton(eraserConfirm, "Cancel", false, -150, 70, () => SetEraser(false));
            var erase = SmallButton(eraserConfirm, "Erase", true, -66, 111, ConfirmErase);
            var et = erase.GetComponentInChildren<Text>(); et.alignment = TextAnchor.MiddleLeft; et.rectTransform.offsetMin = new Vector2(14, 0);
            var gem = UI.Icon(erase.transform, "Gem", "icon_diamond", 16); gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = new Vector2(1, 0.5f); gem.rectTransform.anchoredPosition = new Vector2(-38, 0);
            var cost = UI.Txt(erase.transform, Economy.EraserCost.ToString(), 13, Color.white, Fonts.Title); cost.rectTransform.anchorMin = cost.rectTransform.anchorMax = new Vector2(1, 0.5f); cost.rectTransform.anchoredPosition = new Vector2(-20, 0);
            eraserConfirm.gameObject.SetActive(false);
        }

        static Image SmallButton(RectTransform parent, string label, bool primary, float x, float w, Action onClick)
        {
            var b = UI.Round(parent, "Button · " + label, primary ? Palette.WireRed : Palette.Cream, 17, true);
            var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f); rt.sizeDelta = new Vector2(w, 34); rt.anchoredPosition = new Vector2(x, 0);
            var t = UI.Txt(rt, label, 14, primary ? Color.white : Palette.Text, Fonts.Heavy); UI.Stretch(t.rectTransform);
            UI.Button(b, onClick);
            return b;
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
            SetEraser(false, false);
            SetHintText(null);
            UpdateHud(false);
            FitBoard();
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
            if (movesLeft == 2) Tw.Pop(movesChip.rt, 1.1f, 0.35f);
            else if (movesLeft == 1)
            {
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
            undoBtn.Set(Save.Data.coins < Economy.UndoCost ? ToolButton.State.Unaffordable : history.Count == 0 ? ToolButton.State.Disabled : ToolButton.State.Default);
            hintBtn.Set(Save.Data.coins < Economy.HintCost ? ToolButton.State.Unaffordable : ToolButton.State.Default);
            eraserBtn.Set(Save.Data.diamonds < Economy.EraserCost ? ToolButton.State.Unaffordable : ToolButton.State.Default);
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
            DOVirtual.DelayedCall(tapped ? 0.55f : 0.18f, () =>
            {
                eval = model.Evaluate(state);
                board.Render(state, eval, true);
                foreach (int u in r.unlockedYarns) { board.Fx.Sparkles(board.Yarn(u).home, Palette.Pink, 6, 26f); Feedback.Play("unlock"); }
                if (r.pressedSwitch >= 0) Feedback.Play("click");
                if (r.fellAsleep.Count > 0) Feedback.Play("yawn");
                UpdateHud(true);
                busy = false;
                AfterMove();
            });
        }

        void AfterMove()
        {
            if (eval.crossings == 0) { Win(); return; }
            if (moveLimit >= 0 && movesLeft <= 0) { busy = true; DOVirtual.DelayedCall(0.5f, () => { busy = false; Lose(); }); }
        }

        // ================================================================= tools

        bool Pay(bool diamond, int cost, ToolButton btn, string what)
        {
            if (!Save.Spend(diamond, cost))
            {
                btn.Shake();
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
            if (!free && !Pay(false, Economy.UndoCost, undoBtn, "Undo")) return;
            board.Deselect(); board.ClearHint();
            var snap = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            busy = true;
            if (finished) finished = false;
            Feedback.Play("rewind");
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
            if (!Pay(false, Economy.HintCost, hintBtn, "Hint")) return;
            hintsUsed++;
            var m = sol.path[0];
            var r = model.TryMove(state, m.yarn, m.slot);
            Feedback.Play("chime");
            DOVirtual.DelayedCall(0.45f, () => board.ShowHint(m.yarn, m.slot, r.partnerSlot));
        }

        void ToggleEraser()
        {
            if (busy || finished) return;
            if (eraserMode) { SetEraser(false); return; }
            if (Save.Data.diamonds < Economy.EraserCost)
            {
                eraserBtn.Shake(); diamondPill.Bump();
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
            if (!Pay(true, Economy.EraserCost, eraserBtn, "Eraser")) return;
            int y = eraserPick;
            var next = model.Erase(state, y);
            var yv = board.Yarn(y);
            Feedback.Play("poof");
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
                app.Toast("Yarn erased · -" + Economy.EraserCost, "icon_diamond");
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
                UpdateHud(true);
                busy = false;
            });
        }

        // ================================================================= results

        void Win()
        {
            finished = true; busy = true;
            board.Deselect(); board.ClearHint();
            board.Render(state, eval, true, true);
            Feedback.Play("win"); Feedback.Haptic("success");
            bool first = !Save.Data.rewarded.Contains(data.id);
            if (!Save.Data.completed.Contains(data.id)) Save.Data.completed.Add(data.id);
            if (first) { Save.Data.rewarded.Add(data.id); }
            Save.Commit();
            DOVirtual.DelayedCall(0.9f, () => { busy = false; ShowWin(first); });
        }

        void ShowWin(bool reward)
        {
            int id = data.id;
            var h = app.Sheet(443, s =>
            {
                Confetti(s.root);
                var mochi = UI.Icon(s.panel, "Mochi · Happy", "mochi_happy", 144, 132);
                mochi.rectTransform.anchorMin = mochi.rectTransform.anchorMax = new Vector2(0.5f, 1); mochi.rectTransform.anchoredPosition = new Vector2(0, 0);
                mochi.rectTransform.DOLocalRotate(new Vector3(0, 0, 5), 0.5f).From(new Vector3(0, 0, -5)).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
                SheetKit.At(UI.Txt(s.panel, "Untangled!", 38, Palette.Pink, Fonts.Title).rectTransform, s, 64, 300, 46);
                SheetKit.At(UI.Txt(s.panel, $"Level {id} complete · Mochi is purring", 14, Palette.TextSoft, Fonts.Body).rectTransform, s, 122, 300, 20);
                if (reward)
                {
                    var row = UI.Round(s.panel, "Reward", Palette.Hex("FFF6DE"), 18);
                    SheetKit.At(row.rectTransform, s, 154, 175, 58);
                    var ci = UI.Icon(row.transform, "Icon/Coin", "icon_coin", 32); ci.rectTransform.anchoredPosition = new Vector2(-53, 0);
                    var amt = UI.Txt(row.transform, "+" + Economy.FirstWinCoins, 28, Palette.Text, Fonts.Title); amt.rectTransform.anchoredPosition = new Vector2(-3, 0);
                    var lab = UI.Txt(row.transform, "coins", 14, Palette.TextSoft, Fonts.Heavy); lab.rectTransform.anchoredPosition = new Vector2(50, 0);
                    DOVirtual.DelayedCall(0.7f, () => FlyCoins(ci.rectTransform));
                }
                Stat(s, "MOVES USED", moveLimit >= 0 ? $"{movesUsed} / {moveLimit}" : movesUsed.ToString(), -55);
                Stat(s, "HINTS USED", hintsUsed.ToString(), 55);
                SheetKit.Button(s, "Next level", UI.Style.Primary, 287, () => NextLevel(id), 294);
                SheetKit.Button(s, "Replay", UI.Style.Secondary, 357, () => { app.CloseAllSheets(false); Load(id); }, 294);
            }, false, false, 342);
            h.panel.anchoredPosition = new Vector2(0, -60);
            h.onDismiss = () => { };   // Back/Escape can't close the win sheet: it would leave the player stuck on a finished board
        }

        void Stat(App.SheetHandle s, string label, string value, float x)
        {
            var box = UI.Round(s.panel, "Stat", Palette.Cream, 14);
            var rt = box.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(104, 51); rt.anchoredPosition = new Vector2(x, -(224 + 25));
            var l = UI.Txt(rt, label, 10, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleLeft); l.rectTransform.anchoredPosition = new Vector2(0, 10); l.rectTransform.sizeDelta = new Vector2(80, 14);
            var v = UI.Txt(rt, value, 16, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft); v.rectTransform.anchoredPosition = new Vector2(0, -8); v.rectTransform.sizeDelta = new Vector2(80, 20);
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
            DOVirtual.DelayedCall(0.6f, () => { Save.Data.coins += Economy.FirstWinCoins; Save.Commit(); coinPill.Bump(); Feedback.Play("coin"); });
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
            Feedback.Play("lose"); Feedback.Haptic("error");
            Tw.Shake(movesChip.rt, 5, 3, 0.3f);
            // 07 / A4 · Out of Moves: 361 tall (80 top, 44 bottom, 12 gap). Mochi and X are sheet-relative so they follow the shorter sheet.
            var sheet = app.Sheet(361, s =>
            {
                SheetKit.Mochi(s, "sad").rectTransform.DOLocalRotate(new Vector3(0, 0, -6), 0.6f).SetEase(Ease.OutCubic);
                SheetKit.Close(s, 20);
                SheetKit.Title(s, "Out of moves!", 80, 32);
                SheetKit.Line(s, $"<color=#FF5A6E>●</color>  {eval.crossings} crossing{(eval.crossings == 1 ? "" : "s")} still tangled", 133, 15, Palette.Text);
                var undo = SheetKit.Button(s, "Undo last move", UI.Style.Mint, 189, () => UndoFromLose(s));
                SheetKit.CostChip(undo, Economy.UndoCost);
                SheetKit.Button(s, "Retry level", UI.Style.Primary, 259, () => RetryFromLose(s));
            });
            // X, tap outside and Back can't just close the sheet (that left the player on a board with 0 moves): they retry.
            sheet.onDismiss = () => RetryFromLose(sheet);
        }

        void UndoFromLose(App.SheetHandle s)
        {
            if (s.Closing) return;   // second tap while the sheet is already closing
            if (history.Count == 0) { app.Toast("Nothing to undo · try Retry"); return; }
            // not enough coins: open the coin sheet on top and keep Out of Moves underneath
            if (Save.Data.coins < Economy.UndoCost) { Shop.NeedCoins("Undo", Economy.UndoCost); return; }
            s.onDismiss = null; s.Close();
            Undo(false);
        }

        /// Retry level, X, tap outside or Back on Out of moves.
        void RetryFromLose(App.SheetHandle s)
        {
            if (s.Closing) return;   // double tap on Retry / X / outside: only the first one counts
            s.onDismiss = null; s.Close();
            RestartWithAdCheck("retry_out_of_moves");
        }

        /// Restarts the level. After RetryAdAfterSeconds in the level (paused time included) an ad plays first.
        /// Used by Out of moves (Retry, X, tap outside, Back) and Pause > Restart level.
        void RestartWithAdCheck(string placement)
        {
            bool ad = levelTime >= Economy.RetryAdAfterSeconds;
            Debug.Log($"[Untangle] Restart · {placement} · {levelTime:0.0}s in level · ad: {ad}");
            if (!ad) { Restart(); return; }
            busy = true;
            AdService.ShowInterstitial(placement, () => { busy = false; Restart(); });
        }

        void OpenPause()
        {
            // busy covers the half-second between the last move and Out of moves, so Pause can't open underneath it
            if (finished || busy || app.SheetOpen || OutOfMoves || AdService.Showing) return;
            board.Deselect();
            app.Sheet(483, s =>
            {
                SheetKit.Mochi(s, "neutral");
                SheetKit.Close(s, 20);
                SheetKit.Title(s, "Paused", 80, 32);
                SheetKit.Line(s, moveLimit >= 0 ? $"Level {data.id} · {movesLeft} moves left" : $"Level {data.id} · no move limit", 133, 15, Palette.TextSoft);
                SheetKit.SettingsRow(s, 189);
                SheetKit.Button(s, "Resume", UI.Style.Primary, 241, s.Close);
                // Restart from Pause follows the same 2:15 ad rule as Out of moves. busy blocks the board during the sheet's exit.
                SheetKit.Button(s, "Restart level", UI.Style.Secondary, 311, () => { if (s.Closing) return; s.Close(); busy = true; DOVirtual.DelayedCall(0.3f, () => RestartWithAdCheck("restart_from_pause")); });
                SheetKit.Button(s, "Level select", UI.Style.Secondary, 381, () => { app.Show(app.LevelSelect, Transition.PushRight); });
            });
        }
    }
}
