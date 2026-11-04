using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Untangle.Game
{
    public enum Face { Default, Grumpy, Solved, Asleep, Nervous, Locked }

    public class YarnView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public int index;
        public string color;
        public BoardView board;
        public RectTransform Rt { get; private set; }
        public Face face = (Face)(-1);
        public Vector2 home;

        RectTransform visual;   // scaled/animated child so the hit area stays put
        public const float Size = 40f;
        Image body, ring, shadow, eraserRing, warnRing;
        RectTransform sleepyBadge; Text sleepyText;
        Image twinBadge;
        Coroutine pout;
        bool dragging, lifted;
        Tween wobble;

        public static YarnView Create(BoardView board, Transform parent, int index, string color, Vector2 pos)
        {
            var rt = UI.Rect(parent, "Yarn " + index);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(52, 52);
            rt.anchoredPosition = pos;
            var hit = rt.gameObject.AddComponent<Image>();
            hit.sprite = Art.Get("ui_circle"); hit.color = new Color(1, 1, 1, 0f); hit.raycastTarget = true;
            var v = rt.gameObject.AddComponent<YarnView>();
            v.Rt = rt; v.index = index; v.color = color; v.board = board; v.home = pos;
            // Nov 4: drawn at 40px (was 48); the 52px hit area stays so it is still easy to grab
            float d = Size;
            v.visual = UI.Rect(rt, "Visual"); v.visual.sizeDelta = new Vector2(d, d);
            v.shadow = UI.Img(v.visual, "Shadow", Art.Get("ui_circle"), new Color(0.89f, 0.35f, 0.5f, 0.0f), d + 2, d + 2);
            v.shadow.rectTransform.anchoredPosition = new Vector2(0, -5);
            v.ring = UI.Img(v.visual, "Ring", Art.Get("ui_ring"), new Color(1, 1, 1, 0), d + 6, d + 6);
            v.body = UI.Img(v.visual, "Body", Art.Get("yarn_Default_" + color), Color.white, d, d);
            v.eraserRing = UI.Icon(rt, "EraserRing", "eraser_target", d + 14);
            v.eraserRing.enabled = false;
            v.warnRing = UI.Img(rt, "BlockRing", Art.Get("ui_ring"), new Color(Palette.WireRed.r, Palette.WireRed.g, Palette.WireRed.b, 0), d + 12, d + 12);
            v.warnRing.raycastTarget = false;
            return v;
        }

        // ---------- look ----------

        public void SetFace(Face f, bool animate, float delay = 0f)
        {
            if (f == face) return;
            var old = face;
            face = f;
            string state = f.ToString();
            void Swap() => body.sprite = Art.Yarn(state, color);
            if (!animate || old < 0) { Swap(); UpdatePout(); return; }
            // squash the body only, so it never fights the drop/lift tweens on the visual root
            var brt = body.rectTransform;
            brt.DOKill(); brt.localScale = Vector3.one; brt.anchoredPosition = Vector2.zero;
            var s = DOTween.Sequence().SetTarget(brt).SetDelay(delay);
            s.Append(Tw.SquashPop(brt, Swap));
            if (f == Face.Grumpy) DOVirtual.DelayedCall(delay + 0.1f, () => { if (board != null) board.Fx.Puffs(Rt.anchoredPosition + new Vector2(0, 26)); });
            if (f == Face.Solved) s.Join(Tw.Anchor(brt, new Vector2(0, 8), 0.15f).SetEase(Ease.OutQuad).SetLoops(2, LoopType.Yoyo));
            UpdatePout();
        }

        public void SetColor(string c) { color = c; if (face >= 0) body.sprite = Art.Yarn(face.ToString(), c); }

        void UpdatePout()
        {
            if (pout != null) { StopCoroutine(pout); pout = null; }
            if ((face == Face.Grumpy || face == Face.Nervous) && isActiveAndEnabled) pout = StartCoroutine(PoutLoop(face));
        }

        /// A5: grumpy pout 1.8s, then rest 4-6s; each yarn offset 0-1.5s. Nervous yarns tremble on the same rhythm.
        IEnumerator PoutLoop(Face f)
        {
            yield return new WaitForSeconds(Random.Range(0.6f, 1.5f));
            while (true)
            {
                if (!dragging && !lifted)
                {
                    if (f == Face.Grumpy)
                    {
                        var s = DOTween.Sequence().SetTarget(visual);
                        s.Append(visual.DOScale(new Vector3(1.08f, 0.94f, 1), 0.3f).SetEase(Ease.OutCubic));
                        s.Append(visual.DOLocalRotate(new Vector3(0, 0, 6), 0.12f)).Append(visual.DOLocalRotate(new Vector3(0, 0, -6), 0.24f))
                         .Append(visual.DOLocalRotate(new Vector3(0, 0, 4), 0.2f)).Append(visual.DOLocalRotate(Vector3.zero, 0.16f));
                        s.Append(visual.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
                    }
                    else Tw.Shake(visual, 1.5f, 6, 0.6f);
                }
                yield return new WaitForSeconds(Random.Range(4f, 6f));
            }
        }

        public void StopPout()
        {
            visual.DOKill(); visual.localScale = Vector3.one; visual.localRotation = Quaternion.identity; visual.anchoredPosition = Vector2.zero;
        }

        public void SetSleepyBadge(int left)
        {
            if (left <= 0)
            {
                if (sleepyBadge != null && sleepyBadge.gameObject.activeSelf)
                {
                    var b = sleepyBadge;
                    DOTween.Sequence().Append(Tw.Anchor(b, b.anchoredPosition + new Vector2(0, 8), 0.15f)).Join(b.DOScale(1.2f, 0.15f))
                        .Append(b.DOScale(0f, 0.2f).SetEase(Ease.InBack)).OnComplete(() => b.gameObject.SetActive(false));
                }
                return;
            }
            if (sleepyBadge == null)
            {
                var border = UI.Round(Rt, "SleepyBadge", Palette.WireNormal, 10);
                sleepyBadge = border.rectTransform; sleepyBadge.sizeDelta = new Vector2(32, 21);
                sleepyBadge.anchoredPosition = new Vector2(0, 27);
                var fill = UI.Round(sleepyBadge, "Fill", Color.white, 9); UI.Stretch(fill.rectTransform, 2, 2, 2, 2);
                sleepyText = UI.Txt(sleepyBadge, "", 12, Palette.Text, Fonts.Title); UI.Stretch(sleepyText.rectTransform);
            }
            sleepyBadge.gameObject.SetActive(true); sleepyBadge.localScale = Vector3.one;
            sleepyText.text = "z" + left;
        }

        public void SetTwinBadge(bool on)
        {
            if (on && twinBadge == null)
            {
                twinBadge = UI.Icon(Rt, "TwinBadge", "twin_badge", 20);
                twinBadge.rectTransform.anchoredPosition = new Vector2(15, -15);
            }
            if (twinBadge != null) twinBadge.gameObject.SetActive(on);
        }

        public void SetEraserTarget(bool on, bool selected = false)
        {
            eraserRing.enabled = on;
            eraserRing.DOKill();
            eraserRing.color = Color.white;
            eraserRing.rectTransform.localScale = Vector3.one;
            if (!on) return;
            eraserRing.sprite = Art.Get(selected ? "ui_dashring" : "eraser_target");
            if (selected) { eraserRing.color = Palette.WireRed; Tw.Pop(eraserRing.rectTransform, 1.1f, 0.25f); }
            else eraserRing.rectTransform.DOScale(1.06f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        public void SetDim(bool dim) => UI.Group(gameObject).alpha = dim ? 0.45f : 1f;

        /// Red ring: "this is the yarn ball the wire would cut through". Pulses while on; flash = blink twice and fade.
        public void SetBlocking(bool on)
        {
            if (warnRing == null) return;
            warnRing.DOKill(); warnRing.rectTransform.DOKill();
            warnRing.rectTransform.localScale = Vector3.one;
            var c = Palette.WireRed;
            if (!on) { warnRing.color = new Color(c.r, c.g, c.b, 0); return; }
            warnRing.color = new Color(c.r, c.g, c.b, 0.95f);
            warnRing.rectTransform.DOScale(1.12f, 0.28f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        public void FlashBlocking()
        {
            if (warnRing == null) return;
            var c = Palette.WireRed;
            warnRing.DOKill(); warnRing.rectTransform.DOKill(); warnRing.rectTransform.localScale = Vector3.one;
            warnRing.color = new Color(c.r, c.g, c.b, 0);
            DOTween.Sequence().SetTarget(warnRing)
                .Append(Tw.Tint(warnRing, new Color(c.r, c.g, c.b, 1f), 0.1f)).Append(Tw.Tint(warnRing, new Color(c.r, c.g, c.b, 0.2f), 0.15f))
                .Append(Tw.Tint(warnRing, new Color(c.r, c.g, c.b, 1f), 0.1f)).AppendInterval(0.5f)
                .Append(Tw.Tint(warnRing, new Color(c.r, c.g, c.b, 0f), 0.3f));
            Wiggle();
        }

        // ---------- motion ----------

        public void Lift(bool on, bool wobbleWhileLifted = false)
        {
            lifted = on;
            wobble?.Kill();
            StopPout();
            visual.DOScale(on ? 1.15f : 1f, on ? 0.12f : 0.18f).SetEase(on ? Ease.OutCubic : Ease.OutBack);
            Tw.Tint(ring, new Color(1, 1, 1, on ? 1f : 0f), 0.12f);
            Tw.Tint(shadow, new Color(0.89f, 0.35f, 0.5f, on ? 0.25f : 0f), 0.12f);
            if (on && wobbleWhileLifted)
                wobble = visual.DOLocalRotate(new Vector3(0, 0, 4), 0.18f).From(new Vector3(0, 0, -4)).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
            else visual.DOLocalRotate(Vector3.zero, 0.1f);
            if (!on) UpdatePout();
        }

        /// Drop & snap: spring into the slot with a squash (A2).
        public Tween SnapTo(Vector2 pos, float dur = 0.18f)
        {
            home = pos;
            Rt.DOKill();
            var s = DOTween.Sequence().SetTarget(Rt);
            s.Append(Tw.Anchor(Rt, pos, dur).SetEase(Ease.OutCubic));
            s.AppendCallback(() => Lift(false));
            s.Append(visual.DOScale(new Vector3(1.1f, 0.88f, 1f), 0.08f));
            s.Append(visual.DOScale(1f, 0.25f).SetEase(Ease.OutBack));
            return s;
        }

        public Tween FlyBack(float dur = 0.22f)
        {
            Rt.DOKill();
            var s = DOTween.Sequence().SetTarget(Rt);
            s.Append(Tw.Anchor(Rt, home, dur).SetEase(Ease.OutBack));
            s.AppendCallback(() => Lift(false));
            return s;
        }

        /// Travel on a curved path (tap-to-move 550ms, undo 840ms, restart 810ms).
        public Tween ArcTo(Vector2 to, float dur, float bend = 42f, float lift = 1.15f, bool squash = true)
        {
            Vector2 from = Rt.anchoredPosition;
            home = to;
            Vector2 mid = (from + to) / 2f;
            Vector2 dir = (to - from);
            Vector2 normal = dir.sqrMagnitude > 0.01f ? new Vector2(-dir.y, dir.x).normalized : Vector2.up;
            Vector2 ctrl = mid + normal * bend;
            Rt.DOKill(); visual.DOKill();
            var s = DOTween.Sequence().SetTarget(Rt);
            s.Append(DOTween.To(() => 0f, t =>
            {
                float u = 1 - t;
                Rt.anchoredPosition = u * u * from + 2 * u * t * ctrl + t * t * to;
            }, 1f, dur).SetEase(Ease.InOutCubic));
            s.Join(visual.DOScale(lift, dur * 0.4f).SetEase(Ease.OutCubic));
            s.Join(visual.DOLocalRotate(new Vector3(0, 0, 8), dur * 0.4f));
            s.Insert(dur * 0.6f, visual.DOLocalRotate(Vector3.zero, dur * 0.4f));
            if (squash)
            {
                s.Append(visual.DOScale(new Vector3(1.12f, 0.86f, 1f), 0.08f));
                s.Append(visual.DOScale(1f, 0.25f).SetEase(Ease.OutBack));
            }
            else s.Append(visual.DOScale(1f, 0.15f));
            s.OnComplete(() => { lifted = false; ring.color = new Color(1, 1, 1, 0); shadow.color = new Color(0, 0, 0, 0); UpdatePout(); });
            return s;
        }

        public void Wiggle() => visual.DOPunchRotation(new Vector3(0, 0, 12), 0.25f, 10, 0.6f);
        public void ShakeHead() => DOTween.Sequence().Append(visual.DOLocalRotate(new Vector3(0, 0, 10), 0.08f)).Append(visual.DOLocalRotate(new Vector3(0, 0, -10), 0.16f)).Append(visual.DOLocalRotate(Vector3.zero, 0.08f));

        public Sequence Poof()
        {
            StopPout();
            var s = DOTween.Sequence().SetTarget(Rt);
            s.Append(visual.DOScale(1.3f, 0.18f).SetEase(Ease.OutCubic));
            s.Append(visual.DOScale(0f, 0.18f).SetEase(Ease.InBack));
            s.AppendCallback(() => gameObject.SetActive(false));
            return s;
        }

        public void Revive() { gameObject.SetActive(true); visual.localScale = Vector3.one; UI.Group(gameObject).alpha = 1f; }

        public void PulseHint(bool on)
        {
            ring.DOKill();
            if (on) { ring.color = new Color(Palette.Mint.r, Palette.Mint.g, Palette.Mint.b, 0); }
        }

        // ---------- input ----------

        public void OnPointerDown(PointerEventData e) { dragging = false; board.OnYarnDown(this, e); }
        public void OnPointerUp(PointerEventData e) { if (!dragging) board.OnYarnUp(this, e); }
        public void OnBeginDrag(PointerEventData e) { dragging = true; board.OnYarnBeginDrag(this, e); }
        public void OnDrag(PointerEventData e) { board.OnYarnDrag(this, e); }
        public void OnEndDrag(PointerEventData e) { board.OnYarnEndDrag(this, e); }
        public void OnPointerClick(PointerEventData e) { if (!dragging) board.OnYarnClicked(this); dragging = false; }

        void OnDisable() { if (pout != null) { StopCoroutine(pout); pout = null; } }
        void OnEnable() { if (face >= 0) UpdatePout(); }
    }
}
