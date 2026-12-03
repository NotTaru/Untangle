using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untangle.Game
{
    public class ObstacleView : MonoBehaviour
    {
        [SerializeField] Image img;
        bool disturbed;   // what the art shows (a drag preview can change it)
        bool reacted;     // the state Mochi last reacted to (committed moves only)
        RectTransform Rt => (RectTransform)transform;
        Vector2 home;

        public ObstacleView Setup(Vector2 pos, float radius)
        {
            Rt.anchoredPosition = pos; home = pos;
            Rt.sizeDelta = new Vector2(radius * 2f, radius * 2f);
            return this;
        }

        /// Preview while dragging: swap art only. Commit: twitch 6px, "!" and "mrrp?".
        public void SetDisturbed(bool d, bool react)
        {
            if (d != disturbed)
            {
                disturbed = d;
                img.sprite = Art.Get(d ? "obs_disturbed" : "obs_asleep");
            }
            // the drag preview already swapped the art, so react against the last committed state, not the art
            if (!react || d == reacted) return;
            reacted = d;
            transform.DOKill(); Rt.anchoredPosition = home;
            if (d)
            {
                Tw.Anchor(Rt, home + new Vector2(0, 6), 0.08f).SetLoops(2, LoopType.Yoyo);
                Tw.Shake(transform, 2, 3, 0.3f).SetDelay(0.16f);
                Feedback.Play(Cue.Mrrp, at: transform.position); Feedback.Haptic("light");
            }
            else Tw.Pop(transform, 0.94f, 0.4f);
        }

        /// A render without animation (build, fly-back) shows a committed state: no reaction owed for it.
        public void Settle() => reacted = disturbed;
    }
}
