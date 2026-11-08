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
