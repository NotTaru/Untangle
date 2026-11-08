using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// HUD chip (Crossings / Moves left). The Crossings chip has a progress bar toward 0 crossings.
    public class StatChip : MonoBehaviour
    {
        public enum Tone { Neutral, Danger, Success, Warning }
        [SerializeField] Image bg, border;
        [SerializeField] TMP_Text label, value;
        [SerializeField] RectTransform barTrack;
        [SerializeField] Image barFill;
        Tone tone = (Tone)(-1);
        float BarW => barTrack != null ? barTrack.sizeDelta.x : 0f;

        public RectTransform rt => (RectTransform)transform;

        /// Nov 4: progress toward 0 crossings, so the player can see they are getting closer (1 = solved).
        public void SetProgress(float p, bool animate)
        {
            if (barFill == null) return;
            var barRt = barFill.rectTransform;
            p = Mathf.Clamp01(p);
            var size = new Vector2(Mathf.Max(6f, BarW * p), barRt.sizeDelta.y);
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
                .OnComplete(() => { if (t) Destroy(t.gameObject); });
        }

        public void Set(string v, Tone t, bool bounce)
        {
            bool changed = value.text != v;
            value.text = v;
            if (t != tone)
            {
                tone = t;
                // Figma Stat Chip tones: Danger / Success / Warning / Neutral
                Color fg = t == Tone.Danger ? Palette.WireRed : t == Tone.Success ? Palette.WireSolved : t == Tone.Warning ? Palette.WarningFg : Palette.Text;
                Color back = t == Tone.Danger ? Palette.DangerBg : t == Tone.Success ? Palette.SuccessBg : t == Tone.Warning ? Palette.WarningBg : Color.white;
                Tw.Tint(value, fg, 0.15f); Tw.Tint(bg, back, 0.15f);
                if (border != null) Tw.Tint(border, t == Tone.Warning ? Palette.WarningLine : Palette.Border, 0.15f);
                Tw.Tint(label, t == Tone.Warning ? Palette.WarningFg : Palette.TextSoft, 0.15f);
            }
            if (bounce && changed) Tw.Pop(value.rectTransform, 1.1f, 0.3f);
        }
    }
}
