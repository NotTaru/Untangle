using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untangle.Game
{
    public class SlotView : MonoBehaviour, IPointerClickHandler
    {
        public enum Look { Empty, Target, Origin, Invalid, Allowed, Blocked }
        public int index;
        public BoardView board;
        public Core.SlotType type;
        [SerializeField] Image img, overlay;
        public RectTransform Rt => (RectTransform)transform;
        Tween pulse;
        bool broken, switchOn;
        Look look = Look.Empty;

        // Nov 4: slots drawn at 40px (was 48) to match the smaller yarn balls; lace slots 50 (was 60)
        public const float Size = 40f, ThinSize = 50f;
        static readonly Color IdleTint = new Color(0.86f, 0.8f, 0.78f, 1f);   // empty slots a touch darker so they read on the board

        /// Called right after Instantiate (one prefab per slot type: Prefabs/Board/Slot Normal, Slot Switch, Slot Thin).
        public SlotView Setup(BoardView board, int index, Core.SlotType type, Vector2 pos)
        {
            this.board = board; this.index = index; this.type = type;
            name = "Slot " + index;
            Rt.anchoredPosition = pos;
            return this;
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
                // Motion Spec 2 · Drag & preview: target pulses 1 -> 1.12, 600ms loop, ease-in-out
                transform.localScale = Vector3.one;
                pulse = transform.DOScale(1.12f, 0.3f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetTarget(this);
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
            s.AppendCallback(() => { img.sprite = Art.Get("thin_broken"); Feedback.Play(Cue.Tear, at: transform.position); });
            s.Append(transform.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
        }

        public void Shake() { Tw.Shake(transform, 4, 3, 0.24f); }

        public void OnPointerClick(PointerEventData e) { if (!broken) board.OnSlotClicked(index); }
    }
}
