using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untangle.Game
{
    public enum WireStyle { Normal, Crossing, Blocked, Preview, Solved, Dimmed }

    /// A straight wire drawn with rotated Images: soft glow, body and a dashed white core like the Figma Wire component.
    public class WireView : MonoBehaviour
    {
        RectTransform rt;
        Image glow, body, core, dash;
        public WireStyle Style { get; private set; } = (WireStyle)(-1);
        public Vector2 A { get; private set; }
        public Vector2 B { get; private set; }

        public static WireView Create(Transform parent, string name, float width = 5f)
        {
            var root = UI.Rect(parent, name);
            root.anchorMin = root.anchorMax = new Vector2(0, 1);
            root.pivot = new Vector2(0, 0.5f);
            var w = root.gameObject.AddComponent<WireView>();
            w.rt = root;
            w.glow = Bar(root, "Glow", 13f);
            w.body = Bar(root, "Body", width);
            w.dash = Bar(root, "Dash", width);
            w.dash.sprite = Art.Get("ui_wire_dash"); w.dash.type = Image.Type.Tiled; w.dash.pixelsPerUnitMultiplier = 6f;
            w.core = Bar(root, "Core", 1.6f);
            w.core.sprite = Art.Get("ui_wire_dash"); w.core.type = Image.Type.Tiled; w.core.pixelsPerUnitMultiplier = 7f;
            w.SetStyle(WireStyle.Normal, false);
            return w;
        }

        static Image Bar(RectTransform parent, string name, float h)
        {
            var img = UI.Img(parent, name, Art.Get("ui_wire"), Color.white);
            var r = img.rectTransform;
            r.anchorMin = new Vector2(0, 0.5f); r.anchorMax = new Vector2(1, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(0, h);
            r.anchoredPosition = Vector2.zero;
            return img;
        }

        public void SetEnds(Vector2 a, Vector2 b)
        {
            A = a; B = b;
            Vector2 d = b - a;
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(d.magnitude, 14f);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        public void SetStyle(WireStyle s, bool animate = true, float delay = 0f)
        {
            if (s == Style) return;
            Style = s;
            Color col = s == WireStyle.Crossing || s == WireStyle.Blocked ? Palette.WireRed
                      : s == WireStyle.Solved ? Palette.WireSolved : Palette.WireNormal;
            if (s == WireStyle.Dimmed) col.a = 0.3f;
            bool preview = s == WireStyle.Preview;
            body.enabled = !preview; dash.enabled = preview;
            core.enabled = !preview;
            var glowCol = col; glowCol.a = s == WireStyle.Crossing || s == WireStyle.Blocked ? 0.22f : 0f;
            var coreCol = new Color(1, 1, 1, s == WireStyle.Dimmed ? 0.2f : 0.55f);
            float d = animate ? 0.15f : 0f;
            Tint(body, col, d, delay); Tint(dash, col, d, delay); Tint(glow, glowCol, d, delay); Tint(core, coreCol, d, delay);
        }

        static void Tint(Image img, Color c, float d, float delay)
        {
            img.DOKill();
            if (d <= 0 && delay <= 0) img.color = c;
            else Tw.Tint(img, c, Mathf.Max(d, 0.01f)).SetDelay(delay);
        }

        public void SetAlpha(float a) { var g = UI.Group(gameObject); g.alpha = a; }

        /// While dragging: the dashed preview turns red when the wire would cross another (or break the drop rule).
        public void SetPreviewRed(bool red)
        {
            if (Style != WireStyle.Preview) return;
            dash.DOKill(); glow.DOKill();
            dash.color = red ? Palette.WireRed : Palette.WireNormal;
            glow.color = red ? new Color(Palette.WireRed.r, Palette.WireRed.g, Palette.WireRed.b, 0.22f) : Color.clear;
        }
    }

    public class SlotView : MonoBehaviour, IPointerClickHandler
    {
        public enum Look { Empty, Target, Origin, Invalid, Allowed, Blocked }
        public int index;
        public BoardView board;
        public Core.SlotType type;
        Image img, overlay;
        public RectTransform Rt => (RectTransform)transform;
        Tween pulse;
        bool broken, switchOn;
        Look look = Look.Empty;

        // Nov 4: slots drawn at 40px (was 48) to match the smaller yarn balls; lace slots 50 (was 60)
        public const float Size = 40f, ThinSize = 50f;
        static readonly Color IdleTint = new Color(0.86f, 0.8f, 0.78f, 1f);   // empty slots a touch darker so they read on the board

        public static SlotView Create(BoardView board, Transform parent, int index, Core.SlotType type, Vector2 pos)
        {
            var size = type == Core.SlotType.Thin ? ThinSize : Size;
            string sprite = type == Core.SlotType.Switch ? "switch_off" : type == Core.SlotType.Thin ? "thin_intact" : "slot_empty";
            var img = UI.Icon(parent, "Slot " + index, sprite, size);
            img.raycastTarget = true;
            if (type == Core.SlotType.Normal) img.color = IdleTint;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            var v = img.gameObject.AddComponent<SlotView>();
            v.img = img; v.index = index; v.type = type; v.board = board;
            v.overlay = UI.Icon(rt, "Highlight", "slot_target", Size);
            v.overlay.enabled = false;
            return v;
        }

        /// Empty = idle. Allowed / Blocked = shown on every free slot while a yarn is held, so the player sees all options at once.
        /// Target = the allowed slot under the finger (pulses). Invalid = the blocked slot under the finger.
        public void SetLook(Look l)
        {
            if (broken) return;
            look = l;
            pulse?.Kill(); transform.localScale = Vector3.one;
            bool green = l == Look.Target || l == Look.Allowed, red = l == Look.Invalid || l == Look.Blocked;
            float alpha = l == Look.Blocked ? 0.5f : l == Look.Allowed ? 0.85f : 1f;
            if (type == Core.SlotType.Normal)
            {
                img.sprite = Art.Get(green ? "slot_target" : red ? "slot_invalid" : "slot_empty");
                img.color = l == Look.Origin ? new Color(IdleTint.r, IdleTint.g, IdleTint.b, 0.55f) : l == Look.Empty ? IdleTint : new Color(1, 1, 1, alpha);
                overlay.enabled = false;
            }
            else
            {
                overlay.enabled = green || red;
                overlay.sprite = Art.Get(red ? "slot_invalid" : "slot_target");
                overlay.color = new Color(1, 1, 1, 0.85f * alpha);
            }
            if (l == Look.Target)
            {
                transform.localScale = Vector3.one * 1.1f;
                pulse = transform.DOScale(1.22f, 0.3f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetTarget(this);
            }
            else if (l == Look.Invalid) transform.localScale = Vector3.one * 1.1f;
        }

        public void SetSwitch(bool on, bool animate)
        {
            if (type != Core.SlotType.Switch || switchOn == on) return;
            switchOn = on;
            if (!animate) { img.sprite = Art.Get(on ? "switch_on" : "switch_off"); return; }
            Tw.SquashPop(transform, () => img.sprite = Art.Get(on ? "switch_on" : "switch_off"));
        }

        public void SetBroken(bool b, bool animate)
        {
            if (type != Core.SlotType.Thin || broken == b) return;
            broken = b;
            pulse?.Kill(); overlay.enabled = false;
            img.raycastTarget = !b;
            if (!b) { transform.DOKill(); transform.localScale = Vector3.one; img.sprite = Art.Get("thin_intact"); img.color = Color.white; return; }
            if (!animate) { img.sprite = Art.Get("thin_broken"); return; }
            // A27: shake and crack (200ms), shrink, then crumble
            var s = DOTween.Sequence().SetTarget(this);
            s.AppendCallback(() => img.sprite = Art.Get("thin_cracking"));
            s.Append(Tw.Shake(transform, 3, 3, 0.2f));
            s.Append(transform.DOScale(0.85f, 0.15f));
            s.AppendCallback(() => { img.sprite = Art.Get("thin_broken"); Feedback.Play("tear"); });
            s.Append(transform.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
        }

        public void Shake() { Tw.Shake(transform, 4, 3, 0.24f); }

        public void OnPointerClick(PointerEventData e) { if (!broken) board.OnSlotClicked(index); }
    }

    public class ObstacleView : MonoBehaviour
    {
        Image img;
        bool disturbed;
        RectTransform Rt => (RectTransform)transform;
        Vector2 home;

        public static ObstacleView Create(Transform parent, Vector2 pos, float radius)
        {
            var img = UI.Icon(parent, "Sleeping Mochi", "obs_asleep", radius * 2f);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            var v = img.gameObject.AddComponent<ObstacleView>();
            v.img = img; v.home = pos;
            return v;
        }

        /// Preview while dragging: swap art only. Commit: twitch 6px, "!" and "mrrp?".
        public void SetDisturbed(bool d, bool react)
        {
            if (d == disturbed) return;
            disturbed = d;
            img.sprite = Art.Get(d ? "obs_disturbed" : "obs_asleep");
            if (!react) return;
            transform.DOKill(); Rt.anchoredPosition = home;
            if (d)
            {
                Tw.Anchor(Rt, home + new Vector2(0, 6), 0.08f).SetLoops(2, LoopType.Yoyo);
                Tw.Shake(transform, 2, 3, 0.3f).SetDelay(0.16f);
                Feedback.Play("mrrp"); Feedback.Haptic("light");
            }
            else Tw.Pop(transform, 0.94f, 0.4f);
        }
    }
}
