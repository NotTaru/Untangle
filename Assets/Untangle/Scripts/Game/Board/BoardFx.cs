using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Small particle-like effects made from images: puffs, sparkles, yarn bits, confetti.
    public class BoardFx : MonoBehaviour
    {
        RectTransform root => (RectTransform)transform;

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

        // A12 "Grumpy -> Calm": angles in screen degrees (0 = right, 90 = down), alternating stagger order.
        static readonly float[] burstAng = { -105, -45, 15, 75, 135, 195 };
        static readonly float[] burstSize = { 10, 7, 9, 7, 10, 7 };
        static readonly float[] burstDist = { 26, 22, 27, 23, 26, 22 };
        static readonly int[] burstOrder = { 0, 3, 1, 4, 2, 5 };

        /// A12: a yarn was just freed. Six gold stars burst from its edge, grow then shrink, spin and fade over 450ms, 25ms apart.
        public void FreedBurst(Vector2 pos)
        {
            for (int k = 0; k < burstAng.Length; k++)
            {
                float a = burstAng[k] * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), -Mathf.Sin(a));
                var p = Bit("ui_sparkle", Palette.Coin, pos + dir * 12f, burstSize[k]);
                var c = p.color; c.a = 0; p.color = c;
                var rt = p.rectTransform; rt.localScale = Vector3.zero;
                DOTween.Sequence().SetTarget(rt).SetDelay(burstOrder[k] * 0.025f)
                    .Insert(0f, Tw.Anchor(rt, pos + dir * burstDist[k], 0.45f).SetEase(Ease.OutCubic))
                    .Insert(0f, rt.DOLocalRotate(new Vector3(0, 0, -90), 0.45f).SetEase(Ease.OutCubic))
                    .Insert(0f, rt.DOScale(1.3f, 0.15f).SetEase(Ease.OutCubic))
                    .Insert(0.15f, rt.DOScale(0.5f, 0.3f).SetEase(Ease.InOutSine))
                    .Insert(0f, Tw.Fade(p, 1f, 0.05f).SetEase(Ease.OutCubic))
                    .Insert(0.28f, Tw.Fade(p, 0f, 0.17f).SetEase(Ease.InQuad))
                    .OnComplete(() => Destroy(p.gameObject));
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
