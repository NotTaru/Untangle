using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// 33 · Achievements. Header (unlocked count, points, progress), filters All / Ready / Done and three sections:
    /// Ready to claim, In progress (closest first), Done. Rows come from the Achievements tab of the sheet.
    public class AwardsScreen : MetaScreen
    {
        enum Filter { All, Ready, Done }

        [Header("Heading")]
        [SerializeField] TMP_Text summary;
        [SerializeField] MetaProgressBar overall;

        [Header("Filters (All, Ready, Done)")]
        [SerializeField] Button[] filterButtons = new Button[3];
        [SerializeField] Image[] filterFills = new Image[3], filterBorders = new Image[3], filterShadows = new Image[3];
        [SerializeField] TMP_Text[] filterLabels = new TMP_Text[3];

        [Header("Sections (Ready, In progress, Done): label row + list row")]
        [SerializeField] RectTransform[] sectionLabels = new RectTransform[3];
        [SerializeField] RectTransform[] sectionLists = new RectTransform[3];   // rows; cards go in their Body
        [SerializeField] GoalCard cardTemplate;
        [SerializeField] float cardSpacing = 10f;

        [Header("A33 · Claim")]
        [SerializeField] float ringScale = 1.8f, ringTime = 0.5f, tierSlide = 24f;

        readonly List<GoalCard>[] pools = { new List<GoalCard>(), new List<GoalCard>(), new List<GoalCard>() };
        Filter filter = Filter.All;

        public override void Init(App a)
        {
            base.Init(a);
            cardTemplate.gameObject.SetActive(false);
            for (int i = 0; i < filterButtons.Length; i++) { var f = (Filter)i; UI.Bind(filterButtons[i], () => SetFilter(f)); }
        }

        public override void OnShow() { filter = Filter.All; base.OnShow(); }

        void SetFilter(Filter f)
        {
            if (filter == f) return;
            filter = f;
            Refresh(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 1f;
            MetaMotion.RiseIn(content, this, 0f, 0.04f, riseDistance, 0.25f);
        }

        protected override void Refresh(bool animate)
        {
            var m = Model;
            if (m == null) return;
            var list = m.Achievements();
            int ready = 0, done = 0;
            foreach (var v in list) { if (v.Status == GoalStatus.Claimable) ready++; else if (v.Status == GoalStatus.Claimed) done++; }

            summary.text = $"{m.UnlockedCount} of {m.AchievementCount} unlocked · {m.Points:#,0} points";
            overall.Set(m.AchievementCount == 0 ? 0 : m.UnlockedCount / (float)m.AchievementCount, animate);

            string[] names = { $"All · {list.Count}", $"Ready · {ready}", $"Done · {done}" };
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)filter == i;
                filterLabels[i].text = names[i];
                filterLabels[i].color = on ? Color.white : Palette.Text;
                filterFills[i].color = on ? Palette.Pink : Color.white;
                filterBorders[i].color = on ? Palette.Pink : Palette.Border;
                filterShadows[i].gameObject.SetActive(on);
                var chip = (RectTransform)filterButtons[i].transform;
                chip.sizeDelta = new Vector2(filterLabels[i].GetPreferredValues(names[i]).x + 28f, chip.sizeDelta.y);
            }

            var groups = new List<AchievementView>[] { new List<AchievementView>(), new List<AchievementView>(), new List<AchievementView>() };
            foreach (var v in list) groups[v.Status == GoalStatus.Claimable ? 0 : v.Status == GoalStatus.InProgress ? 1 : 2].Add(v);
            for (int s = 0; s < 3; s++)
            {
                bool visible = groups[s].Count > 0 && (filter == Filter.All || (filter == Filter.Ready && s == 0) || (filter == Filter.Done && s == 2));
                sectionLabels[s].gameObject.SetActive(visible);
                sectionLists[s].gameObject.SetActive(visible);
                Fill(s, visible ? groups[s] : new List<AchievementView>());
            }
            LayoutRebuilder.MarkLayoutForRebuild(content);
        }

        void Fill(int section, List<AchievementView> views)
        {
            var pool = pools[section];
            var body = MetaMotion.Body(sectionLists[section]);
            while (pool.Count < views.Count)
            {
                var c = Instantiate(cardTemplate, body);
                c.gameObject.SetActive(true);
                UI.Bind(c.pill.button, () => Claim(c));
                pool.Add(c);
            }
            float h = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < views.Count;
                pool[i].gameObject.SetActive(on);
                if (!on) continue;
                pool[i].name = "Achievement · " + views[i].def.id;
                pool[i].SetAchievement(views[i]);
                h += pool[i].layout.preferredHeight + (h > 0 ? cardSpacing : 0);
            }
            sectionLists[section].GetComponent<LayoutElement>().preferredHeight = Mathf.Max(1, h);
        }

        // ------------------------------------------------------------ A33 · claim

        void Claim(GoalCard card)
        {
            var m = Model;
            if (m == null || card.status != GoalStatus.Claimable) return;
            var def = m.Catalog.Achievement(card.Id);
            if (def == null) return;
            var row = m.View(def).row;
            bool coins = row.rewardType == RewardType.Coins, diamonds = row.rewardType == RewardType.Diamonds;
            var pill = coins ? coinPill : diamonds ? diamondPill : null;

            suppressRefresh = true;
            if (pill != null) pill.Hold();
            bool ok = m.ClaimAchievement(card.Id, out var reward, out var next);
            suppressRefresh = false;
            if (!ok) { if (pill != null) pill.Release(); return; }

            Feedback.Play(Cue.Unlock);
            Burst(card.medal.transform as RectTransform);
            if (pill != null) RewardFlight.Fly(card.medal.transform as RectTransform, pill, diamonds, 5, pill.Release);
            else app.Toast($"{reward.type} ×{reward.amount} added", "icon_" + reward.type);

            // the card cross-fades into the next tier, sliding in 24px with a spring; then the lists re-sort
            var body = card.body;
            var g = UI.Group(body.gameObject);
            DOTween.Sequence().SetTarget(this)
                .AppendInterval(0.45f)
                .Append(Tw.Fade(g, 0f, 0.15f))
                .AppendCallback(() => { card.SetAchievement(next); body.anchoredPosition = new Vector2(tierSlide, 0); })
                .Append(Tw.Fade(g, 1f, 0.2f))
                .Join(Tw.Anchor(body, Vector2.zero, 0.5f).SetEase(MetaMotion.Spring))
                .AppendInterval(0.35f)
                .AppendCallback(() => Refresh(true));
        }

        /// Gold ring bursts from the medal (scale 1.8, fade) with five spinning sparkles.
        void Burst(RectTransform at)
        {
            if (at == null) return;
            var ring = UI.Icon(app.Overlay, "Ring", "ui_ring", 56);
            ring.color = MetaColors.Gold;
            ring.rectTransform.position = at.position;
            DOTween.Sequence().Append(ring.rectTransform.DOScale(ringScale, ringTime).SetEase(Ease.OutCubic))
                .Join(Tw.Fade(ring, 0f, ringTime).SetEase(Ease.InQuad))
                .OnComplete(() => { if (ring) Destroy(ring.gameObject); });
            for (int i = 0; i < 5; i++)
            {
                var sp = UI.Icon(app.Overlay, "Sparkle", "ui_sparkle", 14);
                sp.color = MetaColors.Gold;
                var rt = sp.rectTransform;
                rt.position = at.position;
                float ang = i * 72f * Mathf.Deg2Rad;
                var to = rt.anchoredPosition + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 48f;
                DOTween.Sequence().Append(Tw.Anchor(rt, to, 0.55f).SetEase(Ease.OutCubic))
                    .Join(rt.DOLocalRotate(new Vector3(0, 0, 360), 0.55f, RotateMode.FastBeyond360))
                    .Join(Tw.Fade(sp, 0f, 0.55f).SetEase(Ease.InQuad))
                    .OnComplete(() => { if (rt) Destroy(rt.gameObject); });
            }
        }
    }
}
