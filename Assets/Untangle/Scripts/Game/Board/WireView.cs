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
        [SerializeField] Image glow, body, core, dash;
        RectTransform rt => (RectTransform)transform;
        public WireStyle Style { get; private set; } = (WireStyle)(-1);
        public Vector2 A { get; private set; }
        public Vector2 B { get; private set; }

        /// Thin variant for switch and twin threads (Prefabs/Board/Wire with a 2px body).
        public void SetWidth(float w)
        {
            body.rectTransform.sizeDelta = new Vector2(0, w);
            dash.rectTransform.sizeDelta = new Vector2(0, w);
        }

        public Image Glow => glow;
        public Image Body => body;
        public Image Dash => dash;
        public Image Core => core;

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
            if (Application.isPlaying) img.DOKill();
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
}
