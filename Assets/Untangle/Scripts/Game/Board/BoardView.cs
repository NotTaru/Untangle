using System.Collections.Generic;
using DG.Tweening;
using Untangle.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untangle.Game
{
    public interface IBoardHost
    {
        bool CanInteract { get; }
        bool EraserMode { get; }
        Board Model { get; }
        BoardState State { get; }
        void OnYarnTouched(int yarn);
        void OnEraserPick(int yarn);
        void CommitMove(MoveResult result, bool tapped);
        void SetHintText(string text);
        /// A drop or tap the rules refused (wire through a yarn, overlap, twin blocked). Used for the first-time explainer.
        void OnMoveRefused(MoveResult result);
    }

    /// The 342 x 412 board. Draws slots, wires, crossing dots, obstacles and yarn, and turns drags/taps into moves.
    public class BoardView : MonoBehaviour, IPointerClickHandler
    {
        public const float W = 342f, H = 412f;
        public IBoardHost host;
        public RectTransform Content { get; private set; }
        public BoardFx Fx { get; private set; }

        RectTransform slotLayer, threadLayer, wireLayer, obstacleLayer, markerLayer, yarnLayer, overlayLayer;
        Board model;
        SlotView[] slots;
        YarnView[] yarns;
        WireView[] wires;
        ObstacleView[] obstacles;
        readonly Dictionary<string, Image> markers = new Dictionary<string, Image>();
        readonly List<(WireView view, int a, int b, bool twin)> threads = new List<(WireView, int, int, bool)>();

        // interaction
        int dragYarn = -1, dragPartner = -1, selected = -1, hoverSlot = -1;
        Vector2 grabOffset, partnerOffset;
        MoveResult hoverResult;
        MoveResult[] options;          // every free slot's result for the yarn being held (null when nothing is held)
        Evaluation previewEval;        // board after the hovered legal move, for the preview dots
        int flaggedYarn = -1;
        int tintedWire = -1; WireStyle tintedWas;   // a still wire the held ball would land on, shown red while hovering
        readonly List<Image> previewMarkers = new List<Image>();
        const string DragHint = "Green = open. Red shows what a drop would cross.";
        RectTransform tooltip; Text tooltipText;
        RectTransform hintRoot;
        bool solvedLook;

        public YarnView Yarn(int i) => yarns[i];
        public SlotView Slot(int i) => slots[i];
        public static Vector2 ToUI(Vec2 p) => new Vector2(p.x, -p.y);
        public Vector2 SlotUI(int s) => ToUI(model.slotPos[s]);

        public static BoardView Create(Transform parent, IBoardHost host)
        {
            var rt = UI.Rect(parent, "Board");
            rt.sizeDelta = new Vector2(W, H);
            var v = rt.gameObject.AddComponent<BoardView>();
            v.host = host;
            // card with stitched edge (Figma "Stitch")
            var shade = UI.Round(rt, "Shadow", new Color(0.91f, 0.81f, 0.76f, 1f), 30, true);
            UI.Stretch(shade.rectTransform, 0, 4, 0, -6);
            var card = UI.Round(rt, "Card", Palette.Board, 30);
            UI.Stretch(card.rectTransform);
            var stitch = UI.Round(rt, "Stitch", Palette.Stitch, 22);
            UI.Stretch(stitch.rectTransform, 10, 10, 10, 10);
            var inner = UI.Round(stitch.transform, "Inner", Palette.Board, 21);
            UI.Stretch(inner.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);

            v.Content = UI.Rect(rt, "Content");
            v.Content.anchorMin = v.Content.anchorMax = new Vector2(0, 1);
            v.Content.pivot = new Vector2(0, 1);
            v.Content.sizeDelta = new Vector2(W, H);
            v.Content.anchoredPosition = Vector2.zero;
            v.slotLayer = Layer(v.Content, "Slots");
            v.obstacleLayer = Layer(v.Content, "Obstacles");
            v.threadLayer = Layer(v.Content, "Threads");
            v.wireLayer = Layer(v.Content, "Wires");
            v.markerLayer = Layer(v.Content, "Markers");
            v.yarnLayer = Layer(v.Content, "Yarn");
            v.overlayLayer = Layer(v.Content, "Overlay");
            v.Fx = BoardFx.Create(Layer(v.Content, "Fx"));
            return v;
        }

        static RectTransform Layer(RectTransform parent, string name)
        {
            var l = UI.Rect(parent, name);
            l.anchorMin = l.anchorMax = new Vector2(0, 1); l.pivot = new Vector2(0, 1);
            l.sizeDelta = new Vector2(W, H); l.anchoredPosition = Vector2.zero;
            return l;
        }

        // ---------------------------------------------------------------- build / render

        public void Build(Board board, BoardState s)
        {
            model = board;
            foreach (Transform t in new[] { slotLayer, threadLayer, wireLayer, obstacleLayer, markerLayer, yarnLayer, overlayLayer }) Clear(t);
            markers.Clear(); threads.Clear(); previewMarkers.Clear(); solvedLook = false;
            dragYarn = selected = hoverSlot = -1; options = null; previewEval = null; flaggedYarn = -1; tintedWire = -1;

            slots = new SlotView[board.SlotCount];
            for (int i = 0; i < slots.Length; i++) slots[i] = SlotView.Create(this, slotLayer, i, board.slotType[i], SlotUI(i));

            obstacles = new ObstacleView[board.obstacles.Length];
            for (int i = 0; i < obstacles.Length; i++) obstacles[i] = ObstacleView.Create(obstacleLayer, ToUI(board.obstacles[i].c), board.obstacles[i].r);

            wires = new WireView[board.wires.Length];
            for (int i = 0; i < wires.Length; i++) wires[i] = WireView.Create(wireLayer, $"Wire {board.yarnId[board.wires[i].a]}{board.yarnId[board.wires[i].b]}");

            yarns = new YarnView[board.YarnCount];
            for (int i = 0; i < yarns.Length; i++) yarns[i] = YarnView.Create(this, yarnLayer, i, board.yarnColor[i], ToUI(board.YarnPos(s, i)));

            // switch threads (pink dashed) and twin threads (thin lavender)
            for (int sl = 0; sl < board.SlotCount; sl++)
                foreach (int y in board.switchUnlocks[sl])
                {
                    var w = WireView.Create(threadLayer, "SwitchThread", 2f);
                    w.SetStyle(WireStyle.Preview, false);
                    foreach (var img in w.GetComponentsInChildren<Image>()) img.color = new Color(Palette.Pink.r, Palette.Pink.g, Palette.Pink.b, img.name == "Dash" ? 0.9f : 0f);
                    threads.Add((w, -1 - sl, y, false));
                }
            for (int y = 0; y < board.YarnCount; y++)
            {
                int p = s.twin[y];
                if (p > y)
                {
                    var w = WireView.Create(threadLayer, "TwinThread", 2f);
                    foreach (var img in w.GetComponentsInChildren<Image>()) img.color = img.name == "Body" ? new Color(Palette.WireNormal.r, Palette.WireNormal.g, Palette.WireNormal.b, 0.75f) : Color.clear;
                    threads.Add((w, y, p, true));
                }
            }
            HideTooltip(); ClearHint();
            Render(s, board.Evaluate(s), false);
        }

        static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject); }

        public void Render(BoardState s, Evaluation e, bool animate, bool solved = false)
        {
            solvedLook = solved;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].SetBroken(s.slotBroken[i], animate);
                slots[i].SetSwitch(s.switchOn[i], animate);
            }
            for (int i = 0; i < yarns.Length; i++)
            {
                var y = yarns[i];
                bool alive = model.Alive(s, i);
                if (!alive) { if (y.gameObject.activeSelf && !animate) y.gameObject.SetActive(false); continue; }
                if (!y.gameObject.activeSelf) y.Revive();
                y.home = ToUI(model.YarnPos(s, i));
                if (!animate && i != dragYarn) { y.Rt.DOKill(); y.Rt.anchoredPosition = y.home; }
                y.SetFace(FaceFor(s, e, i, solved), animate, solved ? i * 0.06f : 0f);
                if (model.yarnLock[i] == LockType.Switch && s.unlocked[i] && y.color != model.yarnColor[i]) y.SetColor(model.yarnColor[i]);
                y.SetSleepyBadge(model.IsSleepyYarn(i) ? s.sleepyLeft[i] : 0);
                y.SetTwinBadge(s.twin[i] >= 0);
            }
            for (int w = 0; w < wires.Length; w++)
            {
                bool alive = model.WireAlive(s, w);
                wires[w].gameObject.SetActive(alive);
                if (!alive) continue;
                wires[w].SetEnds(ToUI(model.YarnPos(s, model.wires[w].a)), ToUI(model.YarnPos(s, model.wires[w].b)));
                bool blocked = false; foreach (var b in e.blocked) if (b.wire == w) blocked = true;
                var style = solved ? WireStyle.Solved : e.wireRed[w] ? (blocked ? WireStyle.Blocked : WireStyle.Crossing) : WireStyle.Normal;
                wires[w].SetStyle(style, animate, solved ? w * 0.06f : 0f);
            }
            for (int o = 0; o < obstacles.Length; o++) obstacles[o].SetDisturbed(e.obstacleDisturbed[o], animate);
            UpdateThreads(s);
            UpdateMarkers(e, animate);
        }

        Face FaceFor(BoardState s, Evaluation e, int i, bool solved)
        {
            if (model.IsLocked(s, i)) return Face.Locked;
            if (solved) return Face.Solved;
            if (model.IsAsleep(s, i)) return Face.Asleep;
            if (model.slotType[s.yarnSlot[i]] == SlotType.Thin) return Face.Nervous;
            if (e.yarnTangled[i]) return Face.Grumpy;
            return Face.Default;
        }

        void UpdateThreads(BoardState s)
        {
            foreach (var (view, a, b, twin) in threads)
            {
                if (twin)
                {
                    bool on = s.twin[a] == b && model.Alive(s, a) && model.Alive(s, b);
                    view.gameObject.SetActive(on);
                    if (on) view.SetEnds(yarns[a].Rt.anchoredPosition, yarns[b].Rt.anchoredPosition);
                }
                else
                {
                    int sl = -1 - a;
                    bool on = !s.unlocked[b] && model.Alive(s, b);
                    if (!on && view.gameObject.activeSelf)
                    {
                        // A24: thread blinks twice, then fades
                        var g = UI.Group(view.gameObject);
                        DOTween.Sequence().Append(Tw.Fade(g, 0.2f, 0.1f)).Append(Tw.Fade(g, 1f, 0.1f)).Append(Tw.Fade(g, 0.2f, 0.1f)).Append(Tw.Fade(g, 1f, 0.1f))
                            .Append(Tw.Fade(g, 0f, 0.2f)).OnComplete(() => view.gameObject.SetActive(false));
                    }
                    else if (on) { view.gameObject.SetActive(true); UI.Group(view.gameObject).alpha = 1; view.SetEnds(SlotUI(sl), ToUI(model.YarnPos(s, b))); }
                }
            }
        }

        void UpdateMarkers(Evaluation e, bool animate)
        {
            var keep = new HashSet<string>();
            foreach (var c in e.crossPairs)
            {
                string k = c.w1 + "x" + c.w2; keep.Add(k);
                var pos = ToUI(c.p);
                if (!markers.TryGetValue(k, out var m)) { m = NewMarker("crossing_marker", 16, pos, animate); markers[k] = m; }
                else { m.rectTransform.anchoredPosition = pos; m.enabled = true; }
            }
            foreach (var b in e.blocked)
            {
                string k = "b" + b.wire + "x" + b.obstacle; keep.Add(k);
                var pos = ClosestOnSegment(wires[b.wire].A, wires[b.wire].B, ToUI(model.obstacles[b.obstacle].c));
                if (!markers.TryGetValue(k, out var m)) { m = NewMarker("blocked_marker", 20, pos, animate); markers[k] = m; }
                else { m.rectTransform.anchoredPosition = pos; m.enabled = true; }
            }
            var dead = new List<string>();
            foreach (var kv in markers) if (!keep.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var k in dead)
            {
                var m = markers[k]; markers.Remove(k);
                if (!animate) { Destroy(m.gameObject); continue; }
                // A12: poof out 180ms + 4 mint sparkles
                Fx.Sparkles(m.rectTransform.anchoredPosition, Palette.Mint, 4, 18f);
                DOTween.Sequence().Append(m.rectTransform.DOScale(0.2f, 0.18f).SetEase(Ease.InBack)).Join(Tw.Fade(m, 0f, 0.18f))
                    .OnComplete(() => Destroy(m.gameObject));
            }
        }

        Image NewMarker(string sprite, float size, Vector2 pos, bool animate)
        {
            var m = UI.Icon(markerLayer, sprite, sprite, size);
            m.rectTransform.anchorMin = m.rectTransform.anchorMax = new Vector2(0, 1);
            m.rectTransform.anchoredPosition = pos;
            if (animate)
            {
                m.rectTransform.localScale = Vector3.zero;
                DOTween.Sequence().SetDelay(0.18f).Append(m.rectTransform.DOScale(1.25f, 0.1f).SetEase(Ease.OutCubic)).Append(m.rectTransform.DOScale(1f, 0.08f));
            }
            return m;
        }

        static Vector2 ClosestOnSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
            return a + ab * t;
        }

        public void SetMarkersVisible(bool on) { foreach (var m in markers.Values) m.enabled = on; }

        // ---------------------------------------------------------------- input: drag

        bool Interactive => host != null && host.CanInteract && !solvedLook;

        Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Content, e.position, e.pressEventCamera, out var local);
            return local;
        }

        public void OnYarnDown(YarnView y, PointerEventData e)
        {
            if (!Interactive) return;
            host.OnYarnTouched(y.index);
            if (host.EraserMode) return;
            var s = host.State;
            if (model.IsLocked(s, y.index)) { y.Wiggle(); Feedback.Play("bonk", 0.5f); return; }
            if (model.IsAsleep(s, y.index)) { y.ShakeHead(); return; }
            if (!model.CanMove(s, y.index)) { y.Wiggle(); return; }
            if (selected != y.index)
            {
                y.Lift(true); Feedback.Play("boop", 0.6f); Feedback.Haptic("light");
                ShowOptions(y.index);   // Nov 4: every free slot says yes or no the moment a yarn is picked up
            }
        }

        public void OnYarnUp(YarnView y, PointerEventData e)
        {
            if (selected != y.index && dragYarn < 0)
            {
                y.Lift(false);
                if (selected >= 0) ShowOptions(selected); else HideOptions();
            }
        }

        // ---------------------------------------------------------------- options: which slots a held yarn can go to

        void ShowOptions(int yarn)
        {
            var s = host.State;
            options = new MoveResult[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == s.yarnSlot[yarn] || !model.SlotFree(s, i)) { slots[i].SetLook(i == s.yarnSlot[yarn] ? SlotView.Look.Origin : SlotView.Look.Empty); continue; }
                options[i] = model.TryMove(s, yarn, i);
                slots[i].SetLook(options[i].ok ? SlotView.Look.Allowed : SlotView.Look.Blocked);
            }
        }

        void HideOptions()
        {
            options = null;
            if (slots != null) foreach (var sl in slots) sl.SetLook(SlotView.Look.Empty);
        }

        SlotView.Look RestLook(int slot)
        {
            if (options == null || slot < 0) return SlotView.Look.Empty;
            if (dragYarn >= 0 && slot == host.State.yarnSlot[dragYarn]) return SlotView.Look.Origin;
            var r = options[slot];
            return r == null ? SlotView.Look.Empty : r.ok ? SlotView.Look.Allowed : SlotView.Look.Blocked;
        }

        MoveResult OptionAt(BoardState s, int yarn, int slot) => options != null && options[slot] != null ? options[slot] : model.TryMove(s, yarn, slot);

        void FlagYarn(int y)
        {
            if (flaggedYarn == y) return;
            if (flaggedYarn >= 0 && flaggedYarn < yarns.Length) yarns[flaggedYarn].SetBlocking(false);
            flaggedYarn = y;
            if (y >= 0) yarns[y].SetBlocking(true);
        }

        /// While a yarn is held over a slot, the wires that don't move show the result too: red only if they would
        /// still cross, and their crossing dots only if those crossings would remain. e = preview or current board.
        void ApplyStill(Evaluation e)
        {
            var s = host.State;
            for (int w = 0; w < wires.Length; w++)
            {
                if (!model.WireAlive(s, w) || Touches(w, dragYarn, dragPartner) || w == tintedWire) continue;
                bool blocked = false; foreach (var b in e.blocked) if (b.wire == w) blocked = true;
                wires[w].SetStyle(e.wireRed[w] ? (blocked ? WireStyle.Blocked : WireStyle.Crossing) : WireStyle.Normal, true);
            }
            var keep = new HashSet<string>();
            foreach (var c in e.crossPairs) keep.Add(c.w1 + "x" + c.w2);
            foreach (var b in e.blocked) keep.Add("b" + b.wire + "x" + b.obstacle);
            foreach (var kv in markers)
            {
                var parts = kv.Key.TrimStart('b').Split('x');
                bool moving = kv.Key[0] == 'b' ? Touches(int.Parse(parts[0]), dragYarn, dragPartner)
                    : Touches(int.Parse(parts[0]), dragYarn, dragPartner) || Touches(int.Parse(parts[1]), dragYarn, dragPartner);
                kv.Value.enabled = !moving && keep.Contains(kv.Key);
            }
        }

        void TintWire(int w)
        {
            UntintWire();
            if (w < 0 || Touches(w, dragYarn, dragPartner)) return;   // moving wires are already drawn by PreviewRed
            tintedWire = w; tintedWas = wires[w].Style;
            wires[w].SetStyle(WireStyle.Crossing, false);
        }

        void UntintWire()
        {
            if (tintedWire >= 0 && tintedWire < wires.Length) wires[tintedWire].SetStyle(tintedWas, false);
            tintedWire = -1;
        }

        void ClearPreviewMarkers()
        {
            foreach (var m in previewMarkers) if (m != null) Destroy(m.gameObject);
            previewMarkers.Clear();
        }

        /// Explains a refused move on the board: the yarn the wire would cut through rings red, the tooltip says why.
        void ExplainRefusal(MoveResult r, int slot, bool flash)
        {
            if (r == null || r.ok) return;
            string why = r.Reason();
            if (flash && r.blockYarn >= 0 && !r.BallOnWire) yarns[r.blockYarn].FlashBlocking();
            if (flash && r.BallOnWire && r.blockWire >= 0 && model.WireAlive(host.State, r.blockWire))
            {
                // the wire the ball would have landed on blinks red, then goes back to its real look
                int w = r.blockWire;
                wires[w].SetStyle(WireStyle.Crossing, false);
                DOVirtual.DelayedCall(1.2f, () =>
                {
                    if (!this || w == tintedWire || !model.WireAlive(host.State, w)) return;
                    var e = model.Evaluate(host.State);
                    bool blocked = false; foreach (var b in e.blocked) if (b.wire == w) blocked = true;
                    wires[w].SetStyle(solvedLook ? WireStyle.Solved : e.wireRed[w] ? (blocked ? WireStyle.Blocked : WireStyle.Crossing) : WireStyle.Normal);
                });
            }
            if (why != null && slot >= 0) ShowTooltip(SlotUI(slot) + new Vector2(0, 42), why);
            host.SetHintText(why);
        }

        public void OnYarnBeginDrag(YarnView y, PointerEventData e)
        {
            if (!Interactive || host.EraserMode || !model.CanMove(host.State, y.index)) return;
            Deselect();
            dragYarn = y.index;
            var s = host.State;
            dragPartner = s.twin[dragYarn] >= 0 && model.Alive(s, s.twin[dragYarn]) ? s.twin[dragYarn] : -1;
            grabOffset = y.Rt.anchoredPosition - Local(e);
            if (dragPartner >= 0) partnerOffset = yarns[dragPartner].home - y.home;
            y.Rt.SetAsLastSibling();
            y.Lift(true);
            if (dragPartner >= 0) yarns[dragPartner].Lift(true);
            slots[s.yarnSlot[dragYarn]].SetLook(SlotView.Look.Origin);
            foreach (int w in model.IncidentWires(dragYarn)) wires[w].SetStyle(WireStyle.Preview, false);
            if (dragPartner >= 0) foreach (int w in model.IncidentWires(dragPartner)) wires[w].SetStyle(WireStyle.Preview, false);
            HideMarkersFor(dragYarn, dragPartner);
            if (options == null) ShowOptions(dragYarn);
            previewEval = null;
            host.SetHintText(DragHint);
        }

        public void OnYarnDrag(YarnView y, PointerEventData e)
        {
            if (dragYarn != y.index) return;
            var s = host.State;
            Vector2 p = Local(e) + grabOffset;
            p.x = Mathf.Clamp(p.x, 10, W - 10); p.y = Mathf.Clamp(p.y, -H + 10, -10);
            y.Rt.anchoredPosition = p;
            if (dragPartner >= 0) yarns[dragPartner].Rt.anchoredPosition = p + partnerOffset;

            // nearest free slot within 36px (occupied slots never take a drop)
            int best = -1; float bestD = 36f;
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == s.yarnSlot[dragYarn] || !model.SlotFree(s, i)) continue;
                float d = Vector2.Distance(SlotUI(i), p);
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best != hoverSlot)
            {
                ClearHover(s);
                hoverSlot = best;
                hoverResult = best >= 0 ? OptionAt(s, dragYarn, best) : null;
                if (best >= 0)
                {
                    bool ok = hoverResult.ok;
                    slots[best].SetLook(ok ? SlotView.Look.Target : SlotView.Look.Invalid);
                    if (hoverResult.partnerSlot >= 0) slots[hoverResult.partnerSlot].SetLook(ok ? SlotView.Look.Target : SlotView.Look.Invalid);
                    // No "5 → 2 crossings" bubble (Nov 3). Nov 4: the wires snap to the slot and show red + crossing dots
                    // for the crossings the drop would make, so the result can be read off the board before letting go.
                    if (ok) { previewEval = model.Evaluate(hoverResult.next); ApplyStill(previewEval); HideTooltip(); host.SetHintText(DragHint); }
                    else
                    {
                        previewEval = null;
                        ApplyStill(model.Evaluate(s));
                        if (hoverResult.BallOnWire) TintWire(hoverResult.blockWire); else FlagYarn(hoverResult.blockYarn);
                        ExplainRefusal(hoverResult, best, false);
                    }
                    ShowPreviewMarkers(s);
                }
                else { previewEval = null; ApplyStill(model.Evaluate(s)); host.SetHintText(DragHint); }
            }
            // magnet: near a free slot the ball leans toward it, so it sits with the wires that snap there
            if (hoverSlot >= 0)
            {
                var q = Vector2.Lerp(p, SlotUI(hoverSlot), 0.6f);
                y.Rt.anchoredPosition = q;
                if (dragPartner >= 0) yarns[dragPartner].Rt.anchoredPosition = q + partnerOffset;
            }
            UpdateDragWires(s);
        }

        void UpdateDragWires(BoardState s)
        {
            // over a slot the moving wires snap to it (that is where they would go); otherwise they follow the finger
            var snap = hoverSlot >= 0 && hoverResult != null && hoverResult.next != null ? hoverResult.next : null;
            Vector2 Pos(int i) => snap != null && (i == dragYarn || i == dragPartner) ? ToUI(model.YarnPos(snap, i)) : yarns[i].Rt.anchoredPosition;
            foreach (int w in model.IncidentWires(dragYarn)) { wires[w].SetEnds(Pos(model.wires[w].a), Pos(model.wires[w].b)); wires[w].SetPreviewRed(PreviewRed(w)); }
            if (dragPartner >= 0) foreach (int w in model.IncidentWires(dragPartner)) { wires[w].SetEnds(Pos(model.wires[w].a), Pos(model.wires[w].b)); wires[w].SetPreviewRed(PreviewRed(w)); }
            UpdateThreads(s);
            foreach (var t in threads) if (t.twin && t.view.gameObject.activeSelf) t.view.SetEnds(Pos(t.a), Pos(t.b));
            if (previewEval != null)
            {
                for (int o = 0; o < obstacles.Length; o++) obstacles[o].SetDisturbed(previewEval.obstacleDisturbed[o], false);
                return;
            }
            // Mochi turns Disturbed immediately as a preview
            var e = model.Evaluate(s);
            for (int o = 0; o < obstacles.Length; o++)
            {
                bool hit = false;
                for (int w = 0; w < wires.Length && !hit; w++)
                {
                    if (!model.WireAlive(s, w)) continue;
                    var mw = model.wires[w];
                    bool moving = mw.a == dragYarn || mw.b == dragYarn || mw.a == dragPartner || mw.b == dragPartner;
                    if (moving) hit = DistToSeg(ToUI(model.obstacles[o].c), wires[w].A, wires[w].B) < model.obstacles[o].r;
                    else foreach (var b in e.blocked) if (b.wire == w && b.obstacle == o) hit = true;
                }
                obstacles[o].SetDisturbed(hit, false);
            }
        }

        static float DistToSeg(Vector2 p, Vector2 a, Vector2 b) => Vector2.Distance(p, ClosestOnSegment(a, b, p));

        bool PreviewRed(int w)
        {
            if (hoverResult != null && !hoverResult.ok) return w == hoverResult.blockWire || w == hoverResult.blockWire2;
            return previewEval != null && previewEval.wireRed[w];
        }

        /// Crossing dots (and Mochi markers) the hovered drop would add, drawn on the moving wires only.
        void ShowPreviewMarkers(BoardState s)
        {
            ClearPreviewMarkers();
            if (previewEval == null || hoverResult == null || hoverResult.next == null) return;
            var next = hoverResult.next;
            bool Moving(int w) => Touches(w, dragYarn, dragPartner);
            foreach (var c in previewEval.crossPairs)
            {
                if (!Moving(c.w1) && !Moving(c.w2)) continue;
                previewMarkers.Add(PreviewMarker("crossing_marker", 16, ToUI(c.p)));
            }
            foreach (var b in previewEval.blocked)
            {
                if (!Moving(b.wire)) continue;
                var a = ToUI(model.YarnPos(next, model.wires[b.wire].a)); var z = ToUI(model.YarnPos(next, model.wires[b.wire].b));
                previewMarkers.Add(PreviewMarker("blocked_marker", 20, ClosestOnSegment(a, z, ToUI(model.obstacles[b.obstacle].c))));
            }
        }

        Image PreviewMarker(string sprite, float size, Vector2 pos)
        {
            var m = UI.Icon(markerLayer, "Preview " + sprite, sprite, size);
            m.rectTransform.anchorMin = m.rectTransform.anchorMax = new Vector2(0, 1);
            m.rectTransform.anchoredPosition = pos;
            m.color = new Color(1, 1, 1, 0.9f);
            m.rectTransform.localScale = Vector3.one * 0.5f;
            m.rectTransform.DOScale(1f, 0.12f).SetEase(Ease.OutBack);
            return m;
        }

        void HideMarkersFor(int y1, int y2)
        {
            foreach (var kv in markers)
            {
                var parts = kv.Key.TrimStart('b').Split('x');
                bool hide = false;
                if (kv.Key[0] == 'b') { int w = int.Parse(parts[0]); hide = Touches(w, y1, y2); }
                else { hide = Touches(int.Parse(parts[0]), y1, y2) || Touches(int.Parse(parts[1]), y1, y2); }
                if (hide) kv.Value.enabled = false;
            }
        }

        bool Touches(int w, int y1, int y2) { var mw = model.wires[w]; return mw.a == y1 || mw.b == y1 || (y2 >= 0 && (mw.a == y2 || mw.b == y2)); }

        void ClearHover(BoardState s)
        {
            if (hoverSlot >= 0) slots[hoverSlot].SetLook(RestLook(hoverSlot));
            if (hoverResult != null && hoverResult.partnerSlot >= 0 && hoverResult.partnerSlot < slots.Length) slots[hoverResult.partnerSlot].SetLook(RestLook(hoverResult.partnerSlot));
            if (dragYarn >= 0) slots[s.yarnSlot[dragYarn]].SetLook(SlotView.Look.Origin);
            hoverSlot = -1; hoverResult = null; previewEval = null;
            ClearPreviewMarkers();
            FlagYarn(-1);
            UntintWire();
            HideTooltip();
        }

        public void OnYarnEndDrag(YarnView y, PointerEventData e)
        {
            if (dragYarn != y.index) return;
            var s = host.State;
            int slot = hoverSlot; var r = hoverResult;
            ClearHover(s);
            HideOptions();
            HideTooltip();
            int partner = dragPartner;
            dragYarn = dragPartner = -1;
            host.SetHintText(null);

            if (r != null && r.ok)
            {
                y.SnapTo(SlotUI(slot));
                if (r.partner >= 0) yarns[r.partner].SnapTo(SlotUI(r.partnerSlot));
                FollowWires(0.2f);
                Feedback.Play("pop"); Feedback.Haptic("medium");
                host.CommitMove(r, false);
                return;
            }
            // A2 invalid drop: slot shakes, yarn flies back, no move used. Nov 4: and the board says why.
            if (slot >= 0) slots[slot].Shake();
            if (r != null && r.partnerSlot >= 0 && r.partnerSlot < slots.Length) slots[r.partnerSlot].Shake();
            Feedback.Play("bonk"); Feedback.Haptic("error");
            if (r != null)
            {
                ExplainRefusal(r, slot, true);
                DOVirtual.DelayedCall(1.6f, () => { if (this && dragYarn < 0) HideTooltip(); });
                host.OnMoveRefused(r);
            }
            float delay = slot >= 0 ? 0.24f : 0f;
            DOVirtual.DelayedCall(delay, () =>
            {
                y.FlyBack();
                if (partner >= 0) yarns[partner].FlyBack();
                DOVirtual.DelayedCall(0.23f, () => Render(host.State, model.Evaluate(host.State), false));
            });
            // keep wires attached while flying back
            DOTween.To(() => 0f, _ => { if (this) RefreshWireEnds(); }, 1f, delay + 0.24f);
        }

        void RefreshWireEnds()
        {
            for (int w = 0; w < wires.Length; w++)
                if (wires[w].gameObject.activeSelf) wires[w].SetEnds(yarns[model.wires[w].a].Rt.anchoredPosition, yarns[model.wires[w].b].Rt.anchoredPosition);
            foreach (var t in threads) if (t.twin && t.view.gameObject.activeSelf) t.view.SetEnds(yarns[t.a].Rt.anchoredPosition, yarns[t.b].Rt.anchoredPosition);
        }

        /// Keeps wires glued to yarn while a tween moves them (undo, restart, tap-to-move).
        public Tween FollowWires(float dur) => DOTween.To(() => 0f, _ => { if (this) RefreshWireEnds(); }, 1f, dur).SetTarget(this);

        // ---------------------------------------------------------------- input: tap-to-move (A18)

        public void OnYarnClicked(YarnView y)
        {
            if (!Interactive) return;
            var s = host.State;
            if (host.EraserMode) { host.OnEraserPick(y.index); return; }
            if (!model.CanMove(s, y.index)) return;
            if (selected == y.index) { Deselect(); return; }
            Deselect();
            selected = y.index;
            y.Lift(true, true);
            ShowOptions(selected);
            host.SetHintText("Tap a green circle to move the yarn there");
        }

        public void OnSlotClicked(int slot)
        {
            if (!Interactive || selected < 0) { Deselect(); return; }
            var s = host.State;
            var r = OptionAt(s, selected, slot);
            if (!r.ok)
            {
                slots[slot].Shake(); Feedback.Play("bonk"); Feedback.Haptic("error");
                ExplainRefusal(r, slot, true);
                host.OnMoveRefused(r);
                return;
            }
            HideTooltip();
            var y = yarns[selected];
            Deselect(false);
            y.ArcTo(SlotUI(slot), 0.55f);
            if (r.partner >= 0) yarns[r.partner].ArcTo(SlotUI(r.partnerSlot), 0.55f);
            FollowWires(0.6f);
            DOVirtual.DelayedCall(0.55f, () => { Feedback.Play("pop"); Feedback.Haptic("medium"); });
            host.CommitMove(r, true);
        }

        public void OnPointerClick(PointerEventData e) { Deselect(); }

        public void Deselect(bool drop = true)
        {
            if (selected >= 0 && drop) yarns[selected].Lift(false);
            selected = -1;
            HideOptions();
            HideTooltip();
            host?.SetHintText(null);
        }

        // ---------------------------------------------------------------- overlays

        public void ShowTooltip(Vector2 pos, string text)
        {
            if (tooltip == null)
            {
                var bg = UI.Round(overlayLayer, "Tooltip", Palette.Text, 15);
                tooltip = bg.rectTransform; tooltip.anchorMin = tooltip.anchorMax = new Vector2(0, 1);
                tooltipText = UI.Txt(tooltip, "", 13, Color.white, Fonts.Heavy);
                UI.Stretch(tooltipText.rectTransform);
            }
            tooltipText.text = text;
            tooltip.sizeDelta = new Vector2(tooltipText.preferredWidth + 22, 30);
            pos.x = Mathf.Clamp(pos.x, tooltip.sizeDelta.x / 2 + 4, W - tooltip.sizeDelta.x / 2 - 4);
            pos.y = Mathf.Clamp(pos.y, -H + 20, -18);
            tooltip.anchoredPosition = pos;
            if (!tooltip.gameObject.activeSelf) { tooltip.gameObject.SetActive(true); tooltip.localScale = Vector3.one * 0.8f; tooltip.DOScale(1f, 0.15f).SetEase(Ease.OutBack); }
        }

        public void HideTooltip() { if (tooltip != null) tooltip.gameObject.SetActive(false); }

        /// Hint (A10): mint ring on the yarn, dashed ring on the slot, dotted arc + "Move here". Pulses until a yarn is touched.
        public void ShowHint(int yarn, int slot, int partnerSlot = -1)
        {
            ClearHint();
            hintRoot = UI.Rect(overlayLayer, "Hint");
            hintRoot.anchorMin = hintRoot.anchorMax = new Vector2(0, 1); hintRoot.pivot = new Vector2(0, 1);
            hintRoot.sizeDelta = new Vector2(W, H); hintRoot.anchoredPosition = Vector2.zero;
            hintRoot.SetSiblingIndex(0);
            Vector2 a = yarns[yarn].home, b = SlotUI(slot);

            var ballRing = Ring(hintRoot, "Hint · Ball", "ui_ring", a, 0f);
            var slotRing = Ring(hintRoot, "Hint · Slot", "ui_dashring", b, 0.7f);
            if (partnerSlot >= 0) Ring(hintRoot, "Hint · Slot2", "ui_dashring", SlotUI(partnerSlot), 0.7f);

            // dotted arc
            Vector2 mid = (a + b) / 2f, dir = b - a;
            Vector2 n = new Vector2(-dir.y, dir.x).normalized * Mathf.Min(60f, dir.magnitude * 0.25f);
            Vector2 ctrl = mid + n;
            int dots = Mathf.Clamp((int)(dir.magnitude / 12f), 6, 30);
            for (int i = 1; i < dots; i++)
            {
                float t = i / (float)dots; float u = 1 - t;
                Vector2 p = u * u * a + 2 * u * t * ctrl + t * t * b;
                if (Vector2.Distance(p, a) < 30 || Vector2.Distance(p, b) < 30) continue;
                var d = UI.Img(hintRoot, "Dot", Art.Get("ui_dot"), Palette.MintDark, 5, 5);
                d.rectTransform.anchorMin = d.rectTransform.anchorMax = new Vector2(0, 1);
                d.rectTransform.anchoredPosition = p;
                d.color = new Color(Palette.MintDark.r, Palette.MintDark.g, Palette.MintDark.b, 0);
                Tw.Fade(d, 1f, 0.2f).SetDelay(0.3f + t * 0.4f);
            }
            var tip = UI.Round(hintRoot, "Tooltip", Palette.MintDark, 15);
            var tipText = UI.Txt(tip.transform, "Move here", 13, Color.white, Fonts.Heavy); UI.Stretch(tipText.rectTransform);
            var trt = tip.rectTransform; trt.anchorMin = trt.anchorMax = new Vector2(0, 1); trt.sizeDelta = new Vector2(86, 30);
            float side = b.x > W - 120 ? -80 : 80;
            trt.anchoredPosition = new Vector2(Mathf.Clamp(b.x + side, 47, W - 47), Mathf.Clamp(b.y, -H + 20, -20));
            trt.localScale = Vector3.zero;
            trt.DOScale(1f, 0.3f).SetDelay(0.8f).SetEase(Ease.OutBack);
        }

        Image Ring(RectTransform parent, string name, string sprite, Vector2 pos, float delay)
        {
            var r = UI.Img(parent, name, Art.Get(sprite), Palette.Mint, 62, 62);
            r.rectTransform.anchorMin = r.rectTransform.anchorMax = new Vector2(0, 1);
            r.rectTransform.anchoredPosition = pos;
            r.rectTransform.localScale = Vector3.one * 0.6f;
            DOTween.Sequence().SetTarget(r.rectTransform).SetDelay(delay)
                .Append(r.rectTransform.DOScale(1f, 0.35f).SetEase(Ease.OutBack))
                .AppendCallback(() => r.rectTransform.DOScale(1.08f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine));
            return r;
        }

        public void ClearHint()
        {
            if (hintRoot == null) return;
            foreach (var t in hintRoot.GetComponentsInChildren<RectTransform>()) t.DOKill();
            Destroy(hintRoot.gameObject); hintRoot = null;
        }

        public bool HintVisible => hintRoot != null;

        // ---------------------------------------------------------------- eraser look

        public void SetEraserMode(bool on, BoardState s)
        {
            for (int i = 0; i < yarns.Length; i++)
            {
                if (!model.Alive(s, i)) continue;
                bool erasable = model.CanErase(s, i);
                yarns[i].SetEraserTarget(on && erasable);
                yarns[i].SetDim(on && !erasable);
            }
            if (!on) { HideTooltip(); foreach (var w in wires) if (w.gameObject.activeSelf) w.SetAlpha(1f); }
        }

        public void SetEraserSelection(int yarn, BoardState s)
        {
            for (int i = 0; i < yarns.Length; i++) if (model.Alive(s, i) && model.CanErase(s, i)) yarns[i].SetEraserTarget(true, i == yarn);
            for (int w = 0; w < wires.Length; w++)
                if (wires[w].gameObject.activeSelf) wires[w].SetAlpha(yarn >= 0 && (model.wires[w].a == yarn || model.wires[w].b == yarn) ? 0.3f : 1f);
        }
    }

    /// Small particle-like effects made from images: puffs, sparkles, yarn bits, confetti.
    public class BoardFx : MonoBehaviour
    {
        RectTransform root;
        public static BoardFx Create(RectTransform layer) { var f = layer.gameObject.AddComponent<BoardFx>(); f.root = layer; return f; }

        Image Bit(string sprite, Color c, Vector2 pos, float size)
        {
            var i = UI.Img(root, sprite, Art.Get(sprite), c, size, size);
            i.rectTransform.anchorMin = i.rectTransform.anchorMax = new Vector2(0, 1);
            i.rectTransform.anchoredPosition = pos;
            return i;
        }

        public void Puffs(Vector2 pos)
        {
            for (int k = 0; k < 3; k++)
            {
                var p = Bit("ui_puff", new Color(1, 1, 1, 0.95f), pos + new Vector2((k - 1) * 10, 0), 14);
                var rt = p.rectTransform;
                DOTween.Sequence().Append(Tw.Anchor(rt, rt.anchoredPosition + new Vector2((k - 1) * 10, 16), 0.4f).SetEase(Ease.OutCubic))
                    .Join(rt.DOScale(1.5f, 0.4f)).Join(Tw.Fade(p, 0, 0.4f)).OnComplete(() => Destroy(p.gameObject));
            }
        }

        public void Sparkles(Vector2 pos, Color c, int count, float dist)
        {
            for (int k = 0; k < count; k++)
            {
                float ang = (k / (float)count) * Mathf.PI * 2 + 0.6f;
                var p = Bit("ui_sparkle", c, pos, 9);
                var rt = p.rectTransform;
                DOTween.Sequence().Append(Tw.Anchor(rt, pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist, 0.38f).SetEase(Ease.OutCubic))
                    .Join(rt.DOScale(0.3f, 0.38f)).Join(Tw.Fade(p, 0, 0.38f).SetEase(Ease.InQuad)).OnComplete(() => Destroy(p.gameObject));
            }
        }

        public void YarnBits(Vector2 pos, Color c)
        {
            for (int k = 0; k < 8; k++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2);
                var p = Bit("ui_confetti", c, pos, 10);
                var rt = p.rectTransform; rt.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360));
                var to = pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(20f, 42f) + new Vector2(0, -12);
                DOTween.Sequence().Append(Tw.Anchor(rt, to, 0.5f).SetEase(Ease.OutCubic)).Join(rt.DOLocalRotate(new Vector3(0, 0, 200), 0.5f, RotateMode.FastBeyond360))
                    .Join(Tw.Fade(p, 0, 0.5f).SetEase(Ease.InQuad)).OnComplete(() => Destroy(p.gameObject));
            }
        }
    }
}
