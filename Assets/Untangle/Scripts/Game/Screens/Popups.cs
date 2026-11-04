using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Sheet layout helpers shared by Pause, Out of moves, Top-up and Coins sheets.
    public static class SheetKit
    {
        /// Places content inside a bottom sheet using Figma sheet-local y (0 = sheet top).
        public static RectTransform At(RectTransform rt, App.SheetHandle h, float y, float w, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, height);
            rt.anchoredPosition = new Vector2(0, -(y + height / 2f));
            return rt;
        }

        public static Text Title(App.SheetHandle h, string text, float y, float size = 32)
        {
            var t = UI.Txt(h.panel, text, size, Palette.Text, Fonts.Title);
            At(t.rectTransform, h, y, 340, 41);
            return t;
        }

        public static Text Line(App.SheetHandle h, string text, float y, float size = 15, Color? c = null)
        {
            var t = UI.Txt(h.panel, text, size, c ?? Palette.TextSoft, Fonts.Body);
            At(t.rectTransform, h, y, 330, 22);
            UI.Wrap(t, 330);
            return t;
        }

        public static Button Button(App.SheetHandle h, string label, UI.Style style, float y, Action onClick, float w = 342, float hgt = 58)
        {
            var b = UI.Pill(h.panel, label, style, onClick);
            At((RectTransform)b.transform, h, y, w, hgt);
            return b;
        }

        /// Price chip inside a pill button, like the Figma Button "Cost" frame (Undo last move [coin 20]).
        /// Shifts the label left so label + chip sit centered together. Offsets are from the 342-wide Figma button.
        public static RectTransform CostChip(Button button, int cost, bool diamond = false, float labelX = -33, float chipX = 75)
        {
            var face = button.transform.Find("Face");
            var label = (RectTransform)face.Find("Label");
            label.offsetMin = new Vector2(labelX, label.offsetMin.y);
            label.offsetMax = new Vector2(labelX, label.offsetMax.y);
            var chip = UI.Round(face, "Cost", new Color(1, 1, 1, 0.3f), 13);
            var rt = UI.Center(chip.rectTransform, chipX, 0, 56, 26);
            var icon = UI.Icon(rt, "Icon", diamond ? "icon_diamond" : "icon_coin", 18);
            icon.rectTransform.anchoredPosition = new Vector2(-13, 0);
            var t = UI.Txt(rt, cost.ToString(), 15, Color.white, Fonts.Title, TextAnchor.MiddleCenter, "Cost value");
            UI.Center(t.rectTransform, 9, 0, 24, 20);
            return rt;
        }

        public static void Close(App.SheetHandle h, float y = 20)
        {
            var b = UI.IconButton(h.panel, "icon_close", h.Dismiss, 44, "Close");
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-46, -(y + 22));
        }

        /// Mochi peeking over the sheet's top edge.
        public static Image Mochi(App.SheetHandle h, string mood, float w = 132, float hgt = 121)
        {
            var m = UI.Icon(h.panel, "Mochi", "mochi_" + mood, w, hgt);
            m.rectTransform.anchorMin = m.rectTransform.anchorMax = new Vector2(0.5f, 1);
            m.rectTransform.anchoredPosition = new Vector2(0, 0);
            return m;
        }

        public static RectTransform Toggle(Transform parent, string label, Func<bool> get, Action<bool> set, float width)
        {
            var bg = UI.Round(parent, "Toggle · " + label, Palette.Cream, 20, true);
            var rt = bg.rectTransform; rt.sizeDelta = new Vector2(width, 40);
            var t = UI.Txt(rt, label, 14, Palette.Text, Fonts.Heavy, TextAnchor.MiddleLeft);
            t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 1); t.rectTransform.offsetMin = new Vector2(14, 0); t.rectTransform.offsetMax = Vector2.zero;
            var track = UI.Round(rt, "Track", Palette.Border, 10);
            var trt = track.rectTransform; trt.anchorMin = trt.anchorMax = new Vector2(1, 0.5f); trt.sizeDelta = new Vector2(34, 20); trt.anchoredPosition = new Vector2(-27, 0);
            var knob = UI.Circle(trt, "Knob", Color.white, 16);
            void Apply(bool on, bool anim)
            {
                // A19: knob slides 14px in 150ms, track fades to mint
                var to = new Vector2(on ? 7 : -7, 0);
                if (anim) { Tw.Anchor(knob.rectTransform, to, 0.15f).SetEase(Ease.OutCubic); Tw.Tint(track, on ? Palette.Mint : Palette.Border, 0.15f); }
                else { knob.rectTransform.anchoredPosition = to; track.color = on ? Palette.Mint : Palette.Border; }
            }
            Apply(get(), false);
            UI.Button(bg, () => { bool v = !get(); set(v); Save.Commit(); Apply(v, true); });
            return rt;
        }

        public static void SettingsRow(App.SheetHandle h, float y)
        {
            var row = UI.Rect(h.panel, "Settings toggles");
            At(row, h, y, 349, 40);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childControlWidth = false; hl.childControlHeight = false; hl.childAlignment = TextAnchor.MiddleCenter;
            Toggle(row, "Sound", () => Save.Data.sound, v => Save.Data.sound = v, 106);
            Toggle(row, "Music", () => Save.Data.music, v => Save.Data.music = v, 102);
            Toggle(row, "Vibration", () => Save.Data.vibration, v => Save.Data.vibration = v, 125);
        }
    }

    /// Placeholder store: sheets are real, purchases are not wired to IAP yet.
    public static class Shop
    {
        /// "Need more diamonds" when need > 0, otherwise the neutral "Get diamonds" sheet (Diamond Pill +).
        public static void OpenDiamonds(string what, int cost = 0)
        {
            var app = App.I;
            bool need = cost > 0;
            app.Sheet(423, h =>
            {
                SheetKit.Close(h, 20);
                var gem = UI.Icon(h.panel, "Gem", "icon_diamond", 58);
                SheetKit.At(gem.rectTransform, h, 32, 58, 58);
                DOTween.Sequence().SetDelay(0.3f).Append(gem.rectTransform.DOScale(1.2f, 0.15f)).Append(gem.rectTransform.DOScale(1f, 0.2f).SetEase(Ease.OutBack))
                    .Append(gem.rectTransform.DOPunchRotation(new Vector3(0, 0, 10), 0.4f, 8));
                SheetKit.Title(h, need ? "Need more diamonds" : "Get diamonds", 98, 26);
                SheetKit.Line(h, need ? $"{what} costs {cost} · You have {Save.Data.diamonds}" : "Use diamonds for Eraser and seasonal themes", 144);
                for (int i = 0; i < Economy.DiamondPacks.Length; i++)
                {
                    var (amount, price, best) = Economy.DiamondPacks[i];
                    var card = UI.Round(h.panel, $"Pack · {amount}", Palette.Cream, 18, true);
                    var rt = SheetKit.At(card.rectTransform, h, 176 + i * 72, 342, 62);
                    var ic = UI.Icon(card.transform, "Icon", "icon_diamond", 29);
                    ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0, 0.5f); ic.rectTransform.anchoredPosition = new Vector2(30, 0);
                    var t = UI.Txt(card.transform, amount.ToString(), 22, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft);
                    t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0, 0.5f); t.rectTransform.pivot = new Vector2(0, 0.5f);
                    t.rectTransform.anchoredPosition = new Vector2(55, 0); t.rectTransform.sizeDelta = new Vector2(60, 30);
                    if (best)
                    {
                        var tag = UI.Round(card.transform, "Best value", Palette.Pink, 9);
                        tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = new Vector2(0, 0.5f); tag.rectTransform.sizeDelta = new Vector2(78, 18);
                        tag.rectTransform.anchoredPosition = new Vector2(142, 0);
                        var tt = UI.Txt(tag.transform, "BEST VALUE", 10, Color.white, Fonts.Heavy); UI.Stretch(tt.rectTransform);
                    }
                    var priceBg = UI.Round(card.transform, "Price", best ? Palette.Pink : Color.white, 14, true);
                    priceBg.rectTransform.anchorMin = priceBg.rectTransform.anchorMax = new Vector2(1, 0.5f);
                    priceBg.rectTransform.sizeDelta = new Vector2(72, 38); priceBg.rectTransform.anchoredPosition = new Vector2(-48, 0);
                    var pt = UI.Txt(priceBg.transform, price, 15, best ? Color.white : Palette.Text, Fonts.Title); UI.Stretch(pt.rectTransform);
                    if (best) priceBg.rectTransform.DOScale(1.06f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetDelay(1f);
                    UI.Button(priceBg, () => app.Toast("Store not connected yet (placeholder)"));
                    // packs slide in from the right with 80ms stagger
                    var to = rt.anchoredPosition; rt.anchoredPosition = to + new Vector2(420, 0);
                    Tw.Anchor(rt, to, 0.4f).SetDelay(0.15f + i * 0.08f).SetEase(Ease.OutCubic);
                }
            });
        }

        public static void NeedCoins(string what, int cost)
        {
            App.I.Sheet(326, h =>
            {
                SheetKit.Close(h, 20);
                var coin = UI.Icon(h.panel, "Coin", "icon_coin", 58);
                SheetKit.At(coin.rectTransform, h, 32, 58, 58);
                Tw.Pop(coin.rectTransform, 1.2f, 0.35f).SetDelay(0.3f);
                SheetKit.Title(h, "Need more coins", 98, 26);
                SheetKit.Line(h, $"{what} costs {cost} · You have {Save.Data.coins}", 144);
                SheetKit.Line(h, $"Clear a new level to earn +{Economy.FirstWinCoins} coins. Undo still works for {Economy.UndoCost}.", 176, 14, Palette.Text);
                SheetKit.Button(h, "Got it", UI.Style.Primary, 228, h.Close);
            });
        }
    }

    /// "New mechanic" popup shown on the first level of each chapter.
    public static class MechanicIntro
    {
        /// Not a mechanic: the drop rule, explained the first time a drop is refused (GameScreen.OnMoveRefused).
        public const string BlockedRule = "blocked";

        static (string title, string body, string leftLabel, string rightLabel) Copy(string key) => key switch
        {
            "sleepingMochi" => ("Sleepy Mochi", "Mochi naps on a cushion. Don't let any wire lie on it. Each wire on a cushion counts as a crossing.", "Around Mochi", "On Mochi = +1"),
            "switch" => ("Switch", "Put any yarn ball on the switch. It stays pressed, and the grey yarn its thread points to wakes up and can move.", "Press the switch", "The lock opens"),
            "sleepy" => ("Sleepy yarn", "The number shows how many moves this yarn has left. When it reaches 0, the yarn falls asleep and stays where it is.", "1 move left", "Then it naps for good"),
            "twins" => ("Twin yarn", "Twins are tied by a thin thread. Drag one and the other copies the move. If the partner's spot isn't free, neither moves.", "Drag one, both move", "Partner blocked = no move"),
            "blocked" => ("Keep wires clear", "Wires can't pass through a yarn ball, and a ball can't sit on a wire. Circles where that would happen show a red X.", "Around the ball", "Through a ball = no"),
            "thin" => ("Thin slot", "A yarn on a lace slot looks nervous: it can stay as long as it likes, but once it moves off, the lace tears and the slot is gone.", "Nervous, but safe", "Leave it, the lace tears"),
            _ => (null, null, null, null),
        };

        public static bool Has(string key) => !string.IsNullOrEmpty(key) && Copy(key).title != null;

        public static void Show(string key, Action onDone)
        {
            var (title, body, l, r) = Copy(key);
            if (title == null) { onDone?.Invoke(); return; }
            var h = App.I.Sheet(418, sh =>
            {
                var tag = UI.Round(sh.panel, "Tag · New", Palette.Pink, 10);
                SheetKit.At(tag.rectTransform, sh, 28, 48, 21);
                var tt = UI.Txt(tag.transform, key == BlockedRule ? "RULE" : "NEW", 11, Color.white, Fonts.Heavy); UI.Stretch(tt.rectTransform);
                SheetKit.Title(sh, title, 60, 28);
                var b = SheetKit.Line(sh, body, 108, 14, Palette.Text); b.rectTransform.sizeDelta = new Vector2(294, 60); UI.Wrap(b, 294);
                // top-aligned under the title so a three-line body grows down, not up into the title
                b.alignment = TextAnchor.UpperCenter; b.rectTransform.anchoredPosition = new Vector2(0, -(108 + 30));
                Pane(sh, key, true, l, -71);
                Pane(sh, key, false, r, 71);
                SheetKit.Button(sh, "Got it", UI.Style.Primary, 336, sh.Close, 294);
            }, false, false, 342);
            h.onClosed = onDone;
        }

        static void Pane(App.SheetHandle h, string key, bool left, string label, float x)
        {
            var pane = UI.Round(h.panel, "Pane", Palette.Cream, 16);
            var rt = pane.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(135, 104);
            rt.anchoredPosition = new Vector2(x, -(185 + 52));
            var lab = UI.Txt(h.panel, (left ? "✓ " : "") + label, 13, left ? Palette.MintDark : Palette.WireRed, Fonts.Heavy);
            lab.rectTransform.anchorMin = lab.rectTransform.anchorMax = new Vector2(0.5f, 1); lab.rectTransform.anchoredPosition = new Vector2(x, -305);
            Image Put(string sprite, float size, Vector2 p) { var i = UI.Icon(rt, sprite, sprite, size); i.rectTransform.anchoredPosition = p; return i; }
            switch (key)
            {
                case "sleepingMochi":
                    Put("obs_asleep", 56, new Vector2(0, 8));
                    if (left) { Bar(rt, new Vector2(-46, -34), new Vector2(46, -34), Palette.WireNormal); Put("yarn_Default_Pink", 34, new Vector2(-46, -34)); Put("yarn_Default_Mint", 34, new Vector2(46, -34)); }
                    else { Bar(rt, new Vector2(-46, 30), new Vector2(46, -30), Palette.WireRed); Put("yarn_Grumpy_Pink", 34, new Vector2(-46, 30)); Put("yarn_Grumpy_Mint", 34, new Vector2(46, -30)); Put("blocked_marker", 20, Vector2.zero); }
                    break;
                case "switch":
                    if (left) { Put("switch_off", 48, new Vector2(-18, -8)); Put("yarn_Default_Mint", 38, new Vector2(30, 18)); }
                    else { Put("yarn_Locked_Grey", 38, new Vector2(-34, 0)); Put("yarn_Default_Pink", 38, new Vector2(34, 0)); }
                    break;
                case "sleepy":
                    if (left) { Put("yarn_Default_Mint", 48, Vector2.zero); var b = UI.Round(rt, "Badge", Palette.WireNormal, 10); b.rectTransform.sizeDelta = new Vector2(30, 21); b.rectTransform.anchoredPosition = new Vector2(0, 28); var bt = UI.Txt(b.transform, "z1", 12, Palette.Text, Fonts.Title); UI.Stretch(bt.rectTransform); }
                    else Put("yarn_Asleep_Mint", 48, Vector2.zero);
                    break;
                case "twins":
                    if (left) { Bar(rt, new Vector2(-32, -8), new Vector2(32, -8), Palette.WireNormal); Put("yarn_Default_Lavender", 38, new Vector2(-32, -8)); Put("yarn_Default_Lavender", 38, new Vector2(32, -8)); Put("twin_badge", 18, new Vector2(-18, -22)); Put("twin_badge", 18, new Vector2(46, -22)); }
                    else { Put("slot_invalid", 38, new Vector2(-32, 26)); Put("yarn_Default_Pink", 38, new Vector2(32, 26)); Put("yarn_Default_Lavender", 38, new Vector2(-32, -20)); Put("yarn_Default_Lavender", 38, new Vector2(32, -20)); }
                    break;
                case "blocked":
                    if (left)
                    {
                        Bar(rt, new Vector2(-46, -22), new Vector2(46, -22), Palette.WireNormal);
                        Put("yarn_Default_Pink", 30, new Vector2(-46, -22)); Put("yarn_Default_Mint", 30, new Vector2(46, -22));
                        Put("yarn_Default_Butter", 30, new Vector2(0, 22));
                    }
                    else
                    {
                        Bar(rt, new Vector2(-46, 0), new Vector2(46, 0), Palette.WireRed);
                        Put("yarn_Grumpy_Pink", 30, new Vector2(-46, 0)); Put("yarn_Grumpy_Mint", 30, new Vector2(46, 0));
                        Put("yarn_Default_Butter", 30, Vector2.zero);
                        var ring = UI.Img(rt, "Ring", Art.Get("ui_ring"), Palette.WireRed, 42, 42); ring.rectTransform.anchoredPosition = Vector2.zero;
                        Put("slot_invalid", 26, new Vector2(0, 34));
                    }
                    break;
                case "thin":
                    if (left) { Put("thin_intact", 60, Vector2.zero); Put("yarn_Nervous_Mint", 41, Vector2.zero); }
                    else { Put("thin_intact", 52, new Vector2(-32, 0)); Put("thin_broken", 52, new Vector2(32, 0)); }
                    break;
            }
        }

        static void Bar(RectTransform parent, Vector2 a, Vector2 b, Color c)
        {
            var img = UI.Img(parent, "Wire", Art.Get("ui_wire"), c);
            var rt = img.rectTransform; rt.pivot = new Vector2(0, 0.5f);
            var d = b - a; rt.anchoredPosition = a; rt.sizeDelta = new Vector2(d.magnitude, 5);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }
}
