using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Colours from the Figma "Untangle / Colors" variables.
    public static class Palette
    {
        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c); return c; }
        public static readonly Color Cream = Hex("FFF6EC");
        public static readonly Color Board = Hex("FFFBF6");
        public static readonly Color Card = Color.white;
        public static readonly Color Text = Hex("5A3E36");
        public static readonly Color TextSoft = Hex("A3877C");
        public static readonly Color Border = Hex("F2DCCF");
        public static readonly Color Stitch = Hex("E8CFC2");
        public static readonly Color Pink = Hex("FF7AA2");
        public static readonly Color PinkDark = Hex("E85D87");
        public static readonly Color Mint = Hex("6ED3B8");
        public static readonly Color MintDark = Hex("3FB394");
        public static readonly Color WireNormal = Hex("B39DDB");
        public static readonly Color WireRed = Hex("FF5A6E");
        public static readonly Color WireSolved = Hex("5CCB8A");
        public static readonly Color Coin = Hex("FFC94A");
        public static readonly Color Diamond = Hex("7DC8FF");
        public static readonly Color Amber = Hex("FFB23F");
        public static readonly Color Scrim = new Color(0.35f, 0.24f, 0.21f, 0.45f);
        public static readonly Color Deco = Hex("FFE6EC");
        // Figma "Untangle / Colors" tokens used by the hand-built prefabs
        public static readonly Color Shadow = Hex("EAD3C6");        // drop shadow under cards and buttons
        public static readonly Color PinkShadow = Hex("E3587F");
        public static readonly Color MintShadow = Hex("3FB394");
        public static readonly Color Locked = Hex("EFE4DC");        // neutral/locked
        public static readonly Color LockedShadow = Hex("E2D3C8");
        public static readonly Color BoardShadow = Hex("F0D9CC");
        public static readonly Color StitchDash = Hex("F2D6C8");
        public static readonly Color PinkBg = Hex("FFE6EC");        // bg/pink
        public static readonly Color DangerBg = Hex("FFF0F2");
        public static readonly Color SuccessBg = Hex("EEFBF4");
        public static readonly Color WarningBg = Hex("FFF3DC");
        public static readonly Color WarningLine = Hex("FFCC80");
        public static readonly Color WarningFg = Hex("DE8714");
        public static readonly Color DiamondLight = Hex("D6EEFF");
        public static readonly Color GradientTop = Hex("FFE3EA");   // screen background: FFE3EA -> FFF6EC at 55%
        public static readonly Color NoteYellow = Hex("FFF0C7");
    }

    /// Sprites exported from Figma (Assets/Untangle/Resources/Sprites), imported as Sprite assets by UntangleSpriteImporter
    /// (ui_round carries its 9-slice border). Prefabs reference them directly; runtime code loads them by name.
    public static class Art
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();

        public static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("Sprites/" + name);
            if (s == null) Debug.LogWarning("[Untangle] Missing sprite " + name);
            cache[name] = s;
            return s;
        }

        public static Sprite Yarn(string state, string color) => Get(state == "Locked" ? "yarn_Locked_Grey" : $"yarn_{state}_{color}");
    }

    /// TMP font assets made from the Figma fonts (Resources/Fonts/*.ttf). Fredoka falls back to Nunito ExtraBold, and all
    /// three fall back to LiberationSans for symbols the Figma fonts lack (∞ in Fredoka, →, ●).
    public static class Fonts
    {
        static TMP_FontAsset title, body, bodyHeavy;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { title = body = bodyHeavy = null; }
        public static TMP_FontAsset Title => title ? title : (title = Load("Fonts/Fredoka-Bold SDF"));
        public static TMP_FontAsset Body => body ? body : (body = Load("Fonts/Nunito-Bold SDF"));
        public static TMP_FontAsset Heavy => bodyHeavy ? bodyHeavy : (bodyHeavy = Load("Fonts/Nunito-ExtraBold SDF"));
        static TMP_FontAsset Load(string path)
        {
            var f = Resources.Load<TMP_FontAsset>(path);
            if (f == null) { Debug.LogWarning("[Untangle] Missing font asset " + path); f = TMP_Settings.defaultFontAsset; }
            return f;
        }
    }

    /// Small uGUI factory. Screens, sheets and widgets are prefabs now; this is used for runtime effects (markers, flying coins,
    /// confetti, tooltips) and by the editor baker that produced the prefabs.
    public static class UI
    {
        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float l = 0, float t = 0, float r = 0, float b = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// Place using Figma frame coordinates (x, y = top-left of the element inside a 390-wide column, anchored to the top).
        public static RectTransform Top(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w / 2f - 195f, -(y + h / 2f));
            return rt;
        }

        /// Same, but anchored to the bottom of the column; y is still the Figma top coordinate in an 844-tall frame.
        public static RectTransform Bottom(RectTransform rt, float x, float y, float w, float h, float frameH = 844f)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w / 2f - 195f, frameH - (y + h / 2f));
            return rt;
        }

        public static RectTransform Center(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
            return rt;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, float w = 0, float h = 0, bool raycast = false)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = raycast;
            if (w > 0) rt.sizeDelta = new Vector2(w, h > 0 ? h : w);
            return img;
        }

        public static Image Icon(Transform parent, string name, string sprite, float w, float h = 0) =>
            Img(parent, name, Art.Get(sprite), Color.white, w, h > 0 ? h : w);

        public static Image Round(Transform parent, string name, Color color, float radius, bool raycast = false)
        {
            var img = Img(parent, name, Art.Get("ui_round"), color, 0, 0, raycast);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 40f / Mathf.Max(1f, radius);
            return img;
        }

        public static TextMeshProUGUI Txt(Transform parent, string text, float size, Color color, TMP_FontAsset font = null, TextAnchor align = TextAnchor.MiddleCenter, string name = "Text")
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font ? font : Fonts.Body;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = Align(align);
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            return t;
        }

        public static TextAlignmentOptions Align(TextAnchor a) => a switch
        {
            TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
            TextAnchor.UpperCenter => TextAlignmentOptions.Top,
            TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
            TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
            TextAnchor.MiddleRight => TextAlignmentOptions.Right,
            TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
            TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
            TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
            _ => TextAlignmentOptions.Center,
        };

        public static TMP_Text Wrap(TMP_Text t, float width)
        {
            t.textWrappingMode = TextWrappingModes.Normal;
            t.rectTransform.sizeDelta = new Vector2(width, t.rectTransform.sizeDelta.y);
            t.lineSpacing = 5f;
            return t;
        }

        public static CanvasGroup Group(GameObject go) { var g = go.GetComponent<CanvasGroup>(); return g != null ? g : go.AddComponent<CanvasGroup>(); }

        public static Button Button(Image target, Action onClick)
        {
            var b = target.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = target;
            target.raycastTarget = true;
            if (onClick != null) Bind(b, onClick);
            target.gameObject.AddComponent<PressScale>();
            return b;
        }

        /// Runtime wiring for a button that lives in a prefab: tap sound, then the action.
        public static Button Bind(Button b, Action onClick)
        {
            b.onClick.AddListener(() => { Feedback.Tap(); onClick?.Invoke(); });
            return b;
        }

        public enum Style { Primary, Secondary, Mint, Ghost }

        /// Pill button like the Figma "Button" component.
        public static Button Pill(Transform parent, string label, Style style, Action onClick, float fontSize = 19, string name = "Button")
        {
            Color fill = style == Style.Primary ? Palette.Pink : style == Style.Mint ? Palette.Mint : Color.white;
            Color shade = style == Style.Primary ? Palette.PinkDark : style == Style.Mint ? Palette.MintDark : Palette.Border;
            Color text = style == Style.Secondary || style == Style.Ghost ? Palette.Text : Color.white;
            var root = Round(parent, name, shade, 29, true);
            var face = Round(root.transform, "Face", fill, 29);
            Stretch(face.rectTransform, 0, 0, 0, 4);
            var t = Txt(face.transform, label, fontSize, text, Fonts.Title, TextAnchor.MiddleCenter, "Label");
            Stretch(t.rectTransform);
            return Button(root, onClick);
        }

        public static Image Circle(Transform parent, string name, Color color, float size, bool raycast = false) =>
            Img(parent, name, Art.Get("ui_circle"), color, size, size, raycast);

        /// White round icon button (Pause, Back, Close...).
        public static Button IconButton(Transform parent, string icon, Action onClick, float size = 48, string name = "IconButton")
        {
            var shadow = Circle(parent, name, Palette.Border, size, true);
            var face = Circle(shadow.transform, "Face", Color.white, size);
            face.rectTransform.anchoredPosition = new Vector2(0, 2);
            face.rectTransform.sizeDelta = new Vector2(size, size - 3);
            Icon(face.transform, "Icon", icon, size * 0.5f);
            return Button(shadow, onClick);
        }

        public static void Deco(Transform parent)
        {
            void D(float x, float y, float s) { var c = Circle(parent, "Deco", Palette.Deco, s); Top(c.rectTransform, x, y, s, s); c.color = new Color(Palette.Deco.r, Palette.Deco.g, Palette.Deco.b, 0.8f); }
            D(300, 90, 80); D(4, 274, 52); D(342, 602, 36); D(-10, 730, 60);
        }

        public static Image Scrim(Transform parent, Action onTap = null)
        {
            var s = Img(parent, "Scrim", Art.Get("ui_round"), Palette.Scrim, 0, 0, true);
            s.type = Image.Type.Sliced; s.pixelsPerUnitMultiplier = 100;
            Stretch(s.rectTransform, -400, -400, -400, -400);
            if (onTap != null) { var b = s.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(() => onTap()); }
            return s;
        }
    }

    public static class Tw
    {
        public static Tween Anchor(RectTransform rt, Vector2 to, float d) => DOTween.To(() => rt.anchoredPosition, v => rt.anchoredPosition = v, to, d).SetTarget(rt);
        public static Tween Fade(CanvasGroup g, float to, float d) => DOTween.To(() => g.alpha, v => g.alpha = v, to, d).SetTarget(g);
        public static Tween Fade(Graphic g, float to, float d) => DOTween.To(() => g.color.a, a => { var c = g.color; c.a = a; g.color = c; }, to, d).SetTarget(g);
        public static Tween Tint(Graphic g, Color to, float d) => DOTween.To(() => g.color, c => g.color = c, to, d).SetTarget(g);
        public static Tween Size(RectTransform rt, Vector2 to, float d) => DOTween.To(() => rt.sizeDelta, v => rt.sizeDelta = v, to, d).SetTarget(rt);
        public static Tween Number(TMP_Text t, int from, int to, float d) =>
            DOTween.To(() => (float)from, v => t.text = Mathf.RoundToInt(v).ToString("#,0"), to, d).SetTarget(t);

        public static Sequence Shake(Transform t, float px = 4, int times = 3, float dur = 0.24f)
        {
            var start = t.localPosition;
            var s = DOTween.Sequence().SetTarget(t);
            float step = dur / (times * 2);
            for (int i = 0; i < times; i++)
            {
                s.Append(t.DOLocalMoveX(start.x + px, step).SetEase(Ease.InOutSine));
                s.Append(t.DOLocalMoveX(start.x - px, step).SetEase(Ease.InOutSine));
            }
            s.Append(t.DOLocalMoveX(start.x, step));
            return s;
        }

        /// Squash and pop (A12 face swap): 1 -> (1.18, 0.82) -> (0.95, 1.06) -> 1 in 450ms. onSqueeze runs at the squeeze.
        public static Sequence SquashPop(Transform t, Action onSqueeze, float baseScale = 1f)
        {
            var s = DOTween.Sequence().SetTarget(t);
            s.Append(t.DOScale(new Vector3(1.18f, 0.82f, 1) * baseScale, 0.1f).SetEase(Ease.OutCubic));
            s.AppendCallback(() => onSqueeze?.Invoke());
            s.Append(t.DOScale(new Vector3(0.95f, 1.06f, 1) * baseScale, 0.15f).SetEase(Ease.OutCubic));
            s.Append(t.DOScale(Vector3.one * baseScale, 0.2f).SetEase(Ease.OutBack));
            return s;
        }

        public static Sequence Pop(Transform t, float to = 1.1f, float d = 0.3f)
        {
            var s = DOTween.Sequence().SetTarget(t);
            s.Append(t.DOScale(to, d * 0.4f).SetEase(Ease.OutCubic));
            s.Append(t.DOScale(1f, d * 0.6f).SetEase(Ease.OutBack));
            return s;
        }
    }
}
