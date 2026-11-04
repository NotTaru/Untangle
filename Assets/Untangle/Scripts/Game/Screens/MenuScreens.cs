using System.Collections.Generic;
using DG.Tweening;
using Untangle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Static decorative board (Home hero and How-to-play demo) drawn from simple pieces.
    public class MiniBoard
    {
        public RectTransform root;
        public readonly Dictionary<string, RectTransform> yarns = new Dictionary<string, RectTransform>();
        public readonly List<(WireView view, string a, string b)> wires = new List<(WireView, string, string)>();

        public static MiniBoard Create(Transform parent, float w, float h)
        {
            var m = new MiniBoard();
            var card = UI.Round(parent, "Board", Palette.Board, 28);
            m.root = card.rectTransform; m.root.sizeDelta = new Vector2(w, h);
            var stitch = UI.Round(m.root, "Stitch", Palette.Stitch, 22); UI.Stretch(stitch.rectTransform, 10, 10, 10, 10);
            var inner = UI.Round(stitch.transform, "Inner", Palette.Board, 21); UI.Stretch(inner.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);
            return m;
        }

        RectTransform At(RectTransform rt, Vector2 p) { rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.anchoredPosition = new Vector2(p.x, -p.y); return rt; }

        public Image Slot(Vector2 p, string sprite = "slot_empty") { var s = UI.Icon(root, "Slot", sprite, 40); At(s.rectTransform, p); return s; }

        public RectTransform Yarn(string id, string state, string color, Vector2 p, float size = 40)
        {
            var y = UI.Img(root, "Yarn " + id, Art.Yarn(state, color), Color.white, size, size);
            yarns[id] = At(y.rectTransform, p);
            return y.rectTransform;
        }

        public WireView Wire(string a, string b, WireStyle style)
        {
            var w = WireView.Create(root, "Wire " + a + b);
            w.transform.SetSiblingIndex(1);
            w.SetStyle(style, false);
            wires.Add((w, a, b));
            Sync();
            return w;
        }

        public void Sync() { foreach (var (v, a, b) in wires) if (yarns.ContainsKey(a) && yarns.ContainsKey(b)) v.SetEnds(yarns[a].anchoredPosition, yarns[b].anchoredPosition); }

        public Image Marker(Vector2 p) { var m = UI.Icon(root, "Crossing marker", "crossing_marker", 16); At(m.rectTransform, p); return m; }
    }

    public class HomeScreen : ScreenBase
    {
        Button play; Text playLabel;
        RectTransform mochi;

        public override void Init(App a, RectTransform r)
        {
            base.Init(a, r);
            UI.Deco(root);
            var settings = UI.IconButton(root, "icon_settings", OpenSettings, 48, "Settings");
            UI.Top((RectTransform)settings.transform, 24, 16, 48, 48);
            CurrencyPill.Create(root, false, 174, 22);
            CurrencyPill.Create(root, true, 268, 22);

            var tag = UI.Round(root, "Tag", Palette.Hex("FFE3EC"), 15);
            UI.Top(tag.rectTransform, 129, 98, 133, 30);
            var tagT = UI.Txt(tag.transform, "YARN PUZZLE", 13, Palette.Pink, Fonts.Heavy); UI.Stretch(tagT.rectTransform);

            var logo = UI.Txt(root, "Untangle", 66, Palette.Pink, Fonts.Title);
            UI.Top(logo.rectTransform, 33, 128, 324, 82);
            var outline = logo.gameObject.AddComponent<Outline>(); outline.effectColor = Palette.Text; outline.effectDistance = new Vector2(2.5f, -2.5f);
            var shadow = logo.gameObject.AddComponent<Shadow>(); shadow.effectColor = Palette.Text; shadow.effectDistance = new Vector2(0, -5);

            var sub = UI.Txt(root, "Gently untangle the yarn.\nMake Mochi purr!", 16, Palette.TextSoft, Fonts.Body);
            UI.Top(sub.rectTransform, 64, 222, 262, 46);

            // hero board (Figma 01 · Hero board)
            var hero = MiniBoard.Create(root, 300, 250);
            UI.Top(hero.root, 45, 290, 300, 250);
            hero.Slot(new Vector2(150, 125));
            hero.Yarn("A", "Grumpy", "Mint", new Vector2(56, 56));
            hero.Yarn("B", "Grumpy", "Lavender", new Vector2(244, 64));
            hero.Yarn("C", "Grumpy", "Pink", new Vector2(60, 196));
            hero.Yarn("D", "Grumpy", "Butter", new Vector2(236, 200));
            hero.Wire("A", "D", WireStyle.Crossing); hero.Wire("B", "C", WireStyle.Crossing);
            hero.Wire("A", "B", WireStyle.Normal); hero.Wire("C", "D", WireStyle.Normal);
            hero.Marker(new Vector2(150, 131));

            var m = UI.Icon(root, "Mochi", "mochi_happy", 162, 148.5f);
            mochi = UI.Top(m.rectTransform, 114, 421, 162, 148.5f);

            var playB = UI.Pill(root, "Play", UI.Style.Primary, () => app.StartLevel(Levels.Current), 22, "Play");
            play = playB; playLabel = playB.GetComponentInChildren<Text>();
            UI.Bottom((RectTransform)playB.transform, 24, 640, 342, 64, 810);
            var how = UI.Pill(root, "How to play", UI.Style.Secondary, () => app.Show(app.HowTo, Transition.SlideFromRight), 17);
            UI.Bottom((RectTransform)how.transform, 24, 718, 167, 58, 810);
            var lv = UI.Pill(root, "Levels", UI.Style.Secondary, () => app.Show(app.LevelSelect, Transition.PushLeft), 17);
            UI.Bottom((RectTransform)lv.transform, 199, 718, 167, 58, 810);
            var foot = UI.Txt(root, "50 levels · No timer · Just relax", 13, Palette.TextSoft, Fonts.Body);
            UI.Bottom(foot.rectTransform, 24, 786, 342, 18, 810);
        }

        public override void OnShow()
        {
            int cur = Levels.Current;
            playLabel.text = Levels.All.TrueForAll(l => Save.IsDone(l.id)) ? "Play again" : $"Play · Level {cur}";
            // A1 idle loop: Mochi sways, play button breathes
            mochi.DOKill(); play.transform.DOKill();
            mochi.localRotation = Quaternion.Euler(0, 0, -4);
            mochi.DOLocalRotate(new Vector3(0, 0, 4), 1.4f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
            play.transform.localScale = Vector3.one;
            play.transform.DOScale(1.03f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        public override void OnHide() { mochi.DOKill(); play.transform.DOKill(); play.transform.localScale = Vector3.one; }

        void OpenSettings()
        {
            app.Sheet(300, s =>
            {
                SheetKit.Mochi(s, "neutral");
                SheetKit.Close(s, 20);
                SheetKit.Title(s, "Settings", 80, 30);
                SheetKit.SettingsRow(s, 140);
                SheetKit.Button(s, "Done", UI.Style.Primary, 200, s.Close);
            });
        }
    }

    public class LevelSelectScreen : ScreenBase
    {
        readonly Dictionary<int, (Image bg, Text num, Image icon, RectTransform rt)> tiles = new Dictionary<int, (Image, Text, Image, RectTransform)>();
        Text countText; RectTransform progressValue, progressYarn;
        ScrollRect scroll;
        int pendingUnlockFrom = -1;
        Tween autoStart;

        public override void Init(App a, RectTransform r)
        {
            base.Init(a, r);
            UI.Deco(root);
            var back = UI.IconButton(root, "icon_back", () => app.Show(app.Home, Transition.PushRight), 48, "Back");
            UI.Top((RectTransform)back.transform, 24, 16, 48, 48);
            var title = UI.Txt(root, "Levels", 22, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft);
            UI.Top(title.rectTransform, 84, 26, 80, 27);
            CurrencyPill.Create(root, false, 174, 22);
            CurrencyPill.Create(root, true, 268, 22);

            var h = UI.Txt(root, "Pick a ball of yarn", 26, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft);
            UI.Top(h.rectTransform, 24, 78, 260, 34);
            countText = UI.Txt(root, "0 / 50 untangled", 14, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleLeft);
            UI.Top(countText.rectTransform, 24, 120, 160, 19);
            var note = UI.Round(root, "Tutorial note", Palette.Hex("EAFBF5"), 12);
            UI.Top(note.rectTransform, 190, 116, 176, 24);
            var nt = UI.Txt(note.transform, "1–5 Tutorial · no move limit", 11, Palette.MintDark, Fonts.Heavy); UI.Stretch(nt.rectTransform);

            var track = UI.Round(root, "Progress track", Palette.Hex("F6E6DC"), 6);
            UI.Top(track.rectTransform, 24, 146, 342, 12);
            var val = UI.Round(track.transform, "Progress value", Palette.Pink, 6);
            progressValue = val.rectTransform; progressValue.anchorMin = new Vector2(0, 0); progressValue.anchorMax = new Vector2(0, 1); progressValue.pivot = new Vector2(0, 0.5f);
            progressValue.sizeDelta = new Vector2(20, 0); progressValue.anchoredPosition = Vector2.zero;
            var py = UI.Icon(track.transform, "Progress yarn", "yarn_Solved_Pink", 29);
            progressYarn = py.rectTransform; progressYarn.anchorMin = progressYarn.anchorMax = new Vector2(0, 0.5f);

            Legend(24, 174, Palette.Mint, "Solved"); Legend(98, 174, Palette.Pink, "Current"); Legend(176, 174, Palette.Hex("D8CBC1"), "Locked");

            // scrolling 5 x 10 grid
            var area = UI.Rect(root, "Scroll area");
            area.anchorMin = new Vector2(0, 0); area.anchorMax = new Vector2(1, 1); area.offsetMin = new Vector2(0, 0); area.offsetMax = new Vector2(0, -206);
            area.gameObject.AddComponent<RectMask2D>();
            var hit = area.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 30;
            var content = UI.Rect(area, "Level grid");
            content.anchorMin = new Vector2(0.5f, 1); content.anchorMax = new Vector2(0.5f, 1); content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(342, 72 * 10 + 80); content.anchoredPosition = new Vector2(0, -12);
            scroll.content = content; scroll.viewport = area;
            for (int i = 1; i <= Progression.LevelCount; i++)
            {
                int id = i;
                var bg = UI.Round(content, "Level " + id, Color.white, 18, true);
                var rt = bg.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.sizeDelta = new Vector2(54, 54);
                rt.anchoredPosition = new Vector2(((id - 1) % 5) * 72 + 27, -(((id - 1) / 5) * 72 + 27));
                var num = UI.Txt(rt, id.ToString(), 20, Palette.Text, Fonts.Title); UI.Stretch(num.rectTransform);
                var icon = UI.Icon(rt, "Icon", "icon_lock", 20); icon.rectTransform.anchoredPosition = new Vector2(0, 0);
                UI.Button(bg, () => TapTile(id));
                tiles[id] = (bg, num, icon, rt);
            }
            var fade = UI.Round(root, "Bottom fade", new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.7f), 1);
            fade.rectTransform.anchorMin = new Vector2(0, 0); fade.rectTransform.anchorMax = new Vector2(1, 0); fade.rectTransform.sizeDelta = new Vector2(0, 40); fade.rectTransform.pivot = new Vector2(0.5f, 0);
            fade.pixelsPerUnitMultiplier = 100;
        }

        void Legend(float x, float y, Color c, string label)
        {
            var dot = UI.Circle(root, "Legend " + label, c, 12); UI.Top(dot.rectTransform, x, y + 3, 12, 12);
            var t = UI.Txt(root, label, 13, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleLeft); UI.Top(t.rectTransform, x + 18, y, 60, 18);
        }

        enum TileState { Done, Current, Locked, Missing }

        TileState StateOf(int id)
        {
            if (!Levels.Exists(id)) return TileState.Missing;
            if (Save.IsDone(id)) return TileState.Done;
            return Levels.IsUnlocked(id) ? TileState.Current : TileState.Locked;
        }

        void Paint(int id, TileState s)
        {
            var (bg, num, icon, rt) = tiles[id];
            rt.DOKill(); rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
            bg.color = s == TileState.Done ? Palette.Mint : s == TileState.Current ? Palette.Pink : s == TileState.Locked ? Palette.Hex("EDE3DC") : Palette.Hex("F4ECE6");
            num.color = s == TileState.Done || s == TileState.Current ? Color.white : Palette.Hex("BFAFA3");
            num.enabled = s != TileState.Locked;
            icon.enabled = s == TileState.Locked || s == TileState.Done;
            icon.sprite = Art.Get(s == TileState.Done ? "icon_check" : "icon_lock");
            icon.color = s == TileState.Done ? Color.white : Palette.Hex("A3877C");
            if (s == TileState.Done) { num.enabled = false; icon.rectTransform.sizeDelta = new Vector2(24, 24); }
            if (s == TileState.Missing) { num.color = new Color(0.75f, 0.69f, 0.64f, 0.6f); }
            if (s == TileState.Current) rt.DOScale(1.06f, 0.7f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        void PaintAll() { foreach (var id in tiles.Keys) Paint(id, StateOf(id)); }

        void SetProgress(int done, bool animate)
        {
            countText.text = $"{done} / {Progression.LevelCount} untangled";
            float w = Mathf.Max(14f, 342f * done / Progression.LevelCount);
            if (animate)
            {
                Tw.Size(progressValue, new Vector2(w, 0), 0.6f).SetEase(Ease.InOutCubic);
                Tw.Anchor(progressYarn, new Vector2(w, 0), 0.6f).SetEase(Ease.InOutCubic);
                progressYarn.DOLocalRotate(new Vector3(0, 0, -360), 0.6f, RotateMode.FastBeyond360);
            }
            else { progressValue.sizeDelta = new Vector2(w, 0); progressYarn.anchoredPosition = new Vector2(w, 0); }
        }

        public void PlayUnlockAfterWin(int completedId) => pendingUnlockFrom = completedId;

        public override void OnShow()
        {
            autoStart?.Kill();
            int done = Save.Data.completed.Count;
            if (pendingUnlockFrom < 0) { PaintAll(); SetProgress(done, false); ScrollTo(Levels.Current); return; }

            // A16 unlock sequence: progress grows, cleared tile -> Done, next tile drops its lock -> Current, then auto-start after 2.5s
            int from = pendingUnlockFrom; pendingUnlockFrom = -1;
            int next = Levels.NextAfter(from);
            PaintAll();
            Paint(from, TileState.Current);
            if (next > 0) Paint(next, TileState.Locked);
            SetProgress(done - 1, false);
            ScrollTo(next > 0 ? next : from);
            var seq = DOTween.Sequence().SetTarget(this);
            seq.AppendInterval(0.4f);
            seq.AppendCallback(() => SetProgress(done, true));
            seq.AppendInterval(0.6f);
            seq.AppendCallback(() => { Paint(from, TileState.Done); Tw.Pop(tiles[from].rt, 1.15f, 0.4f); });
            if (next > 0)
            {
                seq.AppendInterval(0.4f);
                var rt = tiles[next].rt;
                seq.Append(rt.DOLocalRotate(new Vector3(0, 0, 7), 0.07f)).Append(rt.DOLocalRotate(new Vector3(0, 0, -7), 0.14f)).Append(rt.DOLocalRotate(Vector3.zero, 0.07f));
                seq.AppendCallback(() =>
                {
                    var lockIcon = UI.Icon(root, "Falling lock", "icon_lock", 20);
                    lockIcon.rectTransform.position = rt.position;
                    var lrt = lockIcon.rectTransform;
                    DOTween.Sequence().Append(lrt.DOMoveY(lrt.position.y + 20 * app.ScaleFactor, 0.15f).SetEase(Ease.OutQuad))
                        .Append(lrt.DOMoveY(lrt.position.y - 120 * app.ScaleFactor, 0.5f).SetEase(Ease.InQuad))
                        .Join(lrt.DOLocalRotate(new Vector3(0, 0, 90), 0.5f)).Join(Tw.Fade(lockIcon, 0, 0.5f))
                        .OnComplete(() => Object.Destroy(lrt.gameObject));
                    Feedback.Play("unlock");
                    Paint(next, TileState.Current);
                    rt.DOKill(); rt.localScale = Vector3.one * 0.7f;
                    rt.DOScale(1f, 0.35f).SetEase(Ease.OutBack).OnComplete(() => Paint(next, TileState.Current));
                });
                autoStart = DOVirtual.DelayedCall(2.5f + 1.9f, () => { if (app.LevelSelect.root.gameObject.activeInHierarchy) app.StartLevel(next); });
            }
            else seq.AppendCallback(() => app.Toast("More levels coming soon!"));
        }

        public override void OnHide() { autoStart?.Kill(); DOTween.Kill(this); foreach (var t in tiles.Values) t.rt.DOKill(); }

        public override bool OnBack() { app.Show(app.Home, Transition.PushRight); return true; }

        void ScrollTo(int id)
        {
            int row = (id - 1) / 5;
            float y = Mathf.Max(0, row * 72 - 144);
            scroll.content.anchoredPosition = new Vector2(0, y - 12);
        }

        void TapTile(int id)
        {
            autoStart?.Kill();
            var s = StateOf(id);
            var rt = tiles[id].rt;
            if (s == TileState.Done || s == TileState.Current) { app.StartLevel(id); return; }
            // A17: shake ±6px and tilt ±5°, toast
            DOTween.Sequence().Append(Tw.Shake(rt, 6, 3, 0.3f)).Join(rt.DOPunchRotation(new Vector3(0, 0, 5), 0.3f, 8));
            Feedback.Haptic("error");
            app.Toast(s == TileState.Missing ? $"Level {id} isn't in this build yet" : $"Complete level {Levels.Current} first");
        }
    }

    public class HowToPlayScreen : ScreenBase
    {
        MiniBoard demo; Sequence loop;
        Image marker1, target, finger;
        WireView ab, cd;

        public override void Init(App a, RectTransform r)
        {
            base.Init(a, r);
            UI.Deco(root);
            var back = UI.IconButton(root, "icon_back", () => app.Show(app.Home, Transition.PushRight), 48, "Back");
            UI.Top((RectTransform)back.transform, 24, 16, 48, 48);
            var title = UI.Txt(root, "How to play", 22, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft);
            UI.Top(title.rectTransform, 84, 26, 160, 27);
            for (int i = 0; i < 3; i++) { var d = UI.Round(root, "Step", i == 0 ? Palette.Pink : Palette.Border, 4); UI.Top(d.rectTransform, 24 + (i == 0 ? 0 : 30 + (i - 1) * 14), 82, i == 0 ? 24 : 8, 8); }
            var head = UI.Txt(root, "Drag a yarn ball to an empty spot", 26, Palette.Text, Fonts.Title, TextAnchor.UpperLeft);
            UI.Top(head.rectTransform, 24, 102, 300, 64); UI.Wrap(head, 300);
            var sub = UI.Txt(root, "Wires follow the ball. Clear every red crossing to win!", 15, Palette.TextSoft, Fonts.Body, TextAnchor.UpperLeft);
            UI.Top(sub.rectTransform, 24, 176, 330, 40); UI.Wrap(sub, 330);

            demo = MiniBoard.Create(root, 342, 264);
            UI.Top(demo.root, 24, 228, 342, 264);
            target = demo.Slot(new Vector2(171, 72), "slot_target");
            demo.Slot(new Vector2(171, 202));
            demo.Yarn("A", "Grumpy", "Pink", new Vector2(80, 72));
            demo.Yarn("B", "Grumpy", "Mint", new Vector2(262, 202));
            demo.Yarn("C", "Grumpy", "Lavender", new Vector2(262, 72));
            demo.Yarn("D", "Grumpy", "Butter", new Vector2(80, 202));
            ab = demo.Wire("A", "B", WireStyle.Crossing); demo.Wire("B", "C", WireStyle.Normal);
            cd = demo.Wire("C", "D", WireStyle.Crossing); demo.Wire("D", "A", WireStyle.Normal);
            marker1 = demo.Marker(new Vector2(171, 137));
            finger = UI.Icon(demo.root, "Finger", "icon_touch", 36);
            finger.rectTransform.anchorMin = finger.rectTransform.anchorMax = new Vector2(0, 1);

            float y0 = 508;
            Rule(y0, "crossing_marker", "Red wire = crossing. Fix them all!");
            Rule(y0 + 62, "yarn_Locked_Grey", "Locked yarn can't move.");
            Rule(y0 + 124, "slot_invalid", "Wires can't pass through a yarn ball.");

            var go = UI.Pill(root, "Got it! Let's play", UI.Style.Primary, () => app.StartLevel(Levels.Current, Transition.PushLeft), 19);
            UI.Bottom((RectTransform)go.transform, 24, 754, 342, 60, 810);
        }

        void Rule(float y, string icon, string text)
        {
            var row = UI.Round(root, "Rule", Color.white, 16);
            UI.Top(row.rectTransform, 24, y, 342, 54);
            var i = UI.Icon(row.transform, "Icon", icon, 34); i.rectTransform.anchorMin = i.rectTransform.anchorMax = new Vector2(0, 0.5f); i.rectTransform.anchoredPosition = new Vector2(31, 0);
            var t = UI.Txt(row.transform, text, 15, Palette.Text, Fonts.Heavy, TextAnchor.MiddleLeft);
            t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 1); t.rectTransform.offsetMin = new Vector2(60, 0); t.rectTransform.offsetMax = new Vector2(-10, 0);
        }

        void ResetDemo()
        {
            var b = demo.yarns["B"]; b.DOKill(); b.anchoredPosition = new Vector2(262, -202); b.localScale = Vector3.one;
            foreach (var kv in demo.yarns) { kv.Value.GetComponent<Image>().sprite = Art.Yarn("Grumpy", ColorOf(kv.Key)); kv.Value.localScale = Vector3.one; }
            ab.SetStyle(WireStyle.Crossing, false); cd.SetStyle(WireStyle.Crossing, false);
            marker1.enabled = true; marker1.rectTransform.localScale = Vector3.one;
            finger.color = new Color(1, 1, 1, 0); finger.rectTransform.anchoredPosition = new Vector2(280, -224);
            target.enabled = true;
            demo.Sync();
        }

        static string ColorOf(string id) => id == "A" ? "Pink" : id == "B" ? "Mint" : id == "C" ? "Lavender" : "Butter";

        /// A15: loops every 4s - finger presses, drags B to the empty spot, crossing clears, everyone hops.
        public override void OnShow()
        {
            loop?.Kill();
            ResetDemo();
            var b = demo.yarns["B"];
            var f = finger.rectTransform;
            loop = DOTween.Sequence().SetTarget(this);
            loop.Append(Tw.Fade(finger, 1, 0.3f));
            loop.Append(b.DOScale(1.08f, 0.12f)).Join(f.DOScale(0.85f, 0.12f));
            loop.AppendCallback(() => { ab.SetStyle(WireStyle.Preview, false); cd.SetStyle(WireStyle.Preview, false); marker1.enabled = false; });
            loop.Append(Tw.Anchor(b, new Vector2(171, -72), 0.9f).SetEase(Ease.InOutCubic).OnUpdate(demo.Sync))
                .Join(Tw.Anchor(f, new Vector2(189, -94), 0.9f).SetEase(Ease.InOutCubic));
            loop.AppendCallback(() =>
            {
                target.enabled = false;
                ab.SetStyle(WireStyle.Normal); cd.SetStyle(WireStyle.Normal);
                int k = 0;
                foreach (var kv in demo.yarns)
                {
                    var y = kv.Value; var id = kv.Key; float delay = k++ * 0.08f;
                    DOTween.Sequence().SetDelay(delay).Append(Tw.SquashPop(y, () => y.GetComponent<Image>().sprite = Art.Yarn("Default", ColorOf(id))));
                }
            });
            loop.Append(b.DOScale(new Vector3(1.12f, 0.86f, 1), 0.08f)).Append(b.DOScale(1f, 0.25f).SetEase(Ease.OutBack)).Join(f.DOScale(1f, 0.2f)).Join(Tw.Fade(finger, 0, 0.3f));
            loop.AppendInterval(1.4f);
            loop.Append(Tw.Fade(UI.Group(demo.root.gameObject), 0.2f, 0.25f));
            loop.AppendCallback(ResetDemo);
            loop.Append(Tw.Fade(UI.Group(demo.root.gameObject), 1f, 0.25f));
            loop.SetLoops(-1);
        }

        public override void OnHide() { loop?.Kill(); UI.Group(demo.root.gameObject).alpha = 1; }
        public override bool OnBack() { app.Show(app.Home, Transition.PushRight); return true; }
    }
}
