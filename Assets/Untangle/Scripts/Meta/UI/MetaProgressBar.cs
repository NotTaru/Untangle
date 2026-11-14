using DG.Tweening;
using UnityEngine;

namespace Untangle.Meta
{
    /// Figma "Progress Bar": locked-colour track, mint value whose width = track width × progress.
    public class MetaProgressBar : MonoBehaviour
    {
        public RectTransform value;
        float shown = -1;

        public void Set(float fraction, bool animate = false)
        {
            fraction = Mathf.Clamp01(fraction);
            value.DOKill();
            if (!animate || shown < 0) { value.anchorMax = new Vector2(fraction, 1); shown = fraction; return; }
            DOTween.To(() => value.anchorMax.x, x => value.anchorMax = new Vector2(x, 1), fraction, 0.5f).SetEase(Ease.InOutCubic).SetTarget(value);
            shown = fraction;
        }
    }
}
