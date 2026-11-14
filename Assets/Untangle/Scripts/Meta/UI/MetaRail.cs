using DG.Tweening;
using Untangle.Game;
using UnityEngine;

namespace Untangle.Meta
{
    /// 30 · Home side rail (Shop, Quests, Awards) with red count dots, and A29 "Home · Side rail in".
    /// Lives in Home.prefab; HomeScreen doesn't know about it. If meta is off, the rail hides itself.
    public class MetaRail : MonoBehaviour
    {
        [SerializeField] RailButton shop, quests, awards;
        [Tooltip("Home's Mochi: bobs 4px over 2.2s (A29). Optional.")]
        [SerializeField] RectTransform mochi;

        [Header("A29 · Side rail in")]
        [SerializeField] float slideFrom = -90f, firstDelay = 0.2f, step = 0.08f, slideTime = 0.55f, fadeTime = 0.2f;
        [SerializeField] float dotsAt = 0.85f, dotStep = 0.1f, dotTime = 0.4f;
        [SerializeField] float pulseAt = 1.55f, pulseScale = 1.25f, wiggleAngle = 8f;
        [SerializeField] float bob = 4f, bobPeriod = 2.2f;

        Vector2[] rest;
        Vector2 mochiRest;
        bool listening;

        void Awake()
        {
            UI.Bind(shop.button, () => MetaScreens.Open(MetaScreens.Kind.Shop));
            UI.Bind(quests.button, () => MetaScreens.Open(MetaScreens.Kind.Quests));
            UI.Bind(awards.button, () => MetaScreens.Open(MetaScreens.Kind.Awards));
            rest = new[] { shop.rt.anchoredPosition, quests.rt.anchoredPosition, awards.rt.anchoredPosition };
            if (mochi != null) mochiRest = mochi.anchoredPosition;
        }

        void OnEnable()
        {
            bool on = MetaService.Available && MetaScreens.Ready;
            foreach (var b in Buttons) b.gameObject.SetActive(on);
            if (!on) return;
            MetaService.RefreshDay();
            if (!listening) { MetaService.Changed += UpdateBadges; listening = true; }
            UpdateBadges();
            PlayIntro();
        }

        void OnDisable()
        {
            if (listening) { MetaService.Changed -= UpdateBadges; listening = false; }
            DOTween.Kill(this);
            var b = Buttons;
            for (int i = 0; i < b.Length; i++)
            {
                b[i].rt.anchoredPosition = rest[i]; b[i].group.alpha = 1;
                b[i].dot.localScale = Vector3.one; b[i].disc.localRotation = Quaternion.identity;
            }
            if (mochi != null) mochi.anchoredPosition = mochiRest;
        }

        RailButton[] Buttons => new[] { shop, quests, awards };

        void UpdateBadges()
        {
            var m = MetaService.Model;
            if (m == null) return;
            shop.SetCount(m.ShopBadge);
            quests.SetCount(m.QuestsBadge);
            awards.SetCount(m.AwardsBadge);
        }

        void PlayIntro()
        {
            var b = Buttons;
            for (int i = 0; i < b.Length; i++)
            {
                var rt = b[i].rt;
                float d = firstDelay + i * step;
                rt.anchoredPosition = rest[i] + new Vector2(slideFrom, 0);
                b[i].group.alpha = 0;
                Tw.Anchor(rt, rest[i], slideTime).SetDelay(d).SetEase(MetaMotion.Spring).SetTarget(this);
                Tw.Fade(b[i].group, 1, fadeTime).SetDelay(d).SetEase(Ease.OutQuad).SetTarget(this);
            }
            // red dots pop from 0 (bouncy), one after another
            int k = 0;
            foreach (var btn in b)
            {
                if (btn.Count == 0) continue;
                btn.dot.localScale = Vector3.zero;
                btn.dot.DOScale(1f, dotTime).SetDelay(dotsAt + k++ * dotStep).SetEase(MetaMotion.Bouncy).SetTarget(this);
            }
            // draw the eye: the Quests dot pulses and its badge wiggles (or the first rail button with a dot)
            var focus = quests.Count > 0 ? quests : shop.Count > 0 ? shop : awards.Count > 0 ? awards : null;
            if (focus != null)
            {
                DOTween.Sequence().SetTarget(this).AppendInterval(pulseAt)
                    .Append(focus.dot.DOScale(pulseScale, 0.15f).SetEase(MetaMotion.Spring))
                    .Append(focus.dot.DOScale(1f, 0.2f).SetEase(Ease.OutQuad));
                DOTween.Sequence().SetTarget(this).AppendInterval(pulseAt + 0.1f)
                    .Append(focus.disc.DOLocalRotate(new Vector3(0, 0, -wiggleAngle), 0.1f).SetEase(Ease.InOutSine))
                    .Append(focus.disc.DOLocalRotate(new Vector3(0, 0, wiggleAngle * 0.75f), 0.1f).SetEase(Ease.InOutSine))
                    .Append(focus.disc.DOLocalRotate(new Vector3(0, 0, -wiggleAngle * 0.5f), 0.1f).SetEase(Ease.InOutSine))
                    .Append(focus.disc.DOLocalRotate(Vector3.zero, 0.1f).SetEase(Ease.OutQuad));
            }
            if (mochi != null)
            {
                mochi.anchoredPosition = mochiRest;
                DOTween.To(() => 0f, y => mochi.anchoredPosition = mochiRest + new Vector2(0, y), bob, bobPeriod / 2f)
                    .SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetTarget(this);
            }
        }
    }
}
