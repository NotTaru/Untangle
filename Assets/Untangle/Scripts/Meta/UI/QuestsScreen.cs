using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// 32 · Quests: reset timer, 7-day login, today's 3 quests and the daily chest.
    /// Rules live in MetaModel; this screen only shows them and plays A32 (claim).
    public class QuestsScreen : MetaScreen
    {
        [Header("Heading")]
        [SerializeField] TMP_Text resetTimer;

        [Header("7-day login")]
        [SerializeField] DayTile[] days = new DayTile[7];
        [SerializeField] TMP_Text dayTag;
        [SerializeField] PillButton claimDay;

        [Header("Today's quests")]
        [SerializeField] RectTransform questRow;       // content row; its Body lays the cards out
        [SerializeField] RectTransform questList;      // = questRow's Body (Vertical Layout Group)
        [SerializeField] GoalCard cardTemplate;
        [SerializeField] float questSpacing = 10f;

        [Header("Daily chest")]
        [SerializeField] RectTransform chestIcon;
        [SerializeField] MetaProgressBar chestBar;
        [SerializeField] TMP_Text chestCount;
        [SerializeField] PricePill chestPill;

        readonly List<GoalCard> cards = new List<GoalCard>();
        float tick;

        public override void Init(App a)
        {
            base.Init(a);
            cardTemplate.gameObject.SetActive(false);
            claimDay.Bind(ClaimLogin);
            for (int i = 0; i < days.Length; i++) UI.Bind(days[i].button, ClaimLogin);
            UI.Bind(chestPill.button, OpenChest);
        }

        protected override void Refresh(bool animate)
        {
            var m = Model;
            if (m == null) return;
            UpdateTimer();

            // login
            var login = m.Login();
            for (int d = 0; d < days.Length; d++) days[d].Set(d + 1, m.Catalog.login[d], login.days[d]);
            dayTag.text = $"DAY {login.current} / {MetaConfig.LoginDays}";
            claimDay.Text = login.canClaim ? $"Claim day {login.current}" : "See you tomorrow";
            claimDay.Button.interactable = login.canClaim;

            // quests
            var quests = m.Quests();
            while (cards.Count < quests.Count)
            {
                var c = Instantiate(cardTemplate, questList);
                c.gameObject.SetActive(true);
                int k = cards.Count;
                UI.Bind(c.pill.button, () => ClaimQuest(cards[k]));
                cards.Add(c);
            }
            float h = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                bool on = i < quests.Count;
                cards[i].gameObject.SetActive(on);
                if (!on) continue;
                cards[i].name = "Quest · " + quests[i].row.id;
                cards[i].SetQuest(quests[i]);
                h += cards[i].layout.preferredHeight + (h > 0 ? questSpacing : 0);
            }
            var le = questRow.GetComponent<LayoutElement>();
            le.preferredHeight = Mathf.Max(1, h);

            // chest
            int done = m.QuestsClaimedCount, total = Mathf.Max(1, m.QuestsCount);
            chestBar.Set(done / (float)total, animate);
            chestCount.text = $"{done}/{m.QuestsCount}";
            if (m.State.chestOpened) chestPill.Set(PricePill.Kind.Claimed, "Opened");
            else if (m.ChestClaimable) chestPill.Set(PricePill.Kind.Claim, "Open");
            else chestPill.Set(PricePill.Kind.Locked, "Open");

            LayoutRebuilder.MarkLayoutForRebuild(content);
        }

        void Update()
        {
            tick -= Time.unscaledDeltaTime;
            if (tick > 0) return;
            tick = 20f;
            UpdateTimer();
            if (Model != null && Model.RefreshDay(Levels.Current)) Refresh(true);   // midnight passed while open
        }

        void UpdateTimer() { if (Model != null) resetTimer.text = MetaText.Short(Model.UntilReset); }

        // ------------------------------------------------------------ A32 · claim

        void ClaimLogin()
        {
            var m = Model;
            if (m == null) return;
            var v = m.Login();
            if (!v.canClaim) return;
            var tile = days[v.current - 1];
            var row = m.Catalog.login[v.current - 1];
            if (row == null) return;

            suppressRefresh = true;
            bool coins = row.rewardType == RewardType.Coins, diamonds = row.rewardType == RewardType.Diamonds;
            if (coins) coinPill.Hold();
            if (diamonds) diamondPill.Hold();
            if (row.HasSecond && row.rewardType2 == RewardType.Diamonds) diamondPill.Hold();
            m.ClaimLogin(out _);
            suppressRefresh = false;

            // tile pops to 1.1, cross-fades to Claimed, bouncy settle; the button becomes "See you tomorrow"
            Feedback.Play(Cue.Pop);
            tile.transform.DOKill();
            DOTween.Sequence().SetTarget(this)
                .Append(tile.transform.DOScale(1.1f, 0.15f).SetEase(Ease.OutCubic))
                .AppendCallback(() => Refresh(true))
                .Append(tile.transform.DOScale(1f, 0.5f).SetEase(MetaMotion.Bouncy));
            var tileRt = (RectTransform)tile.transform;
            if (coins) RewardFlight.Fly(tileRt, coinPill, false, 5, coinPill.Release);
            if (diamonds) RewardFlight.Fly(tileRt, diamondPill, true, 5, diamondPill.Release);
            if (row.HasSecond && row.rewardType2 == RewardType.Diamonds) RewardFlight.Fly(tileRt, diamondPill, true, 5, diamondPill.Release);
            foreach (var r in row.Rewards)
                if (RewardType.IsTool(r.type)) app.Toast($"{Cap(r.type)} ×{r.amount} added", "icon_" + r.type);
        }

        void ClaimQuest(GoalCard card)
        {
            var m = Model;
            if (m == null || card.status != GoalStatus.Claimable) return;
            var q = m.Quests().Find(v => v.row.id == card.Id);
            if (q.row == null) return;
            bool coins = q.row.rewardType == RewardType.Coins, diamonds = q.row.rewardType == RewardType.Diamonds;
            var pill = coins ? coinPill : diamonds ? diamondPill : null;
            suppressRefresh = true;
            if (pill != null) pill.Hold();
            bool ok = m.ClaimQuest(card.Id, out var reward);
            suppressRefresh = false;
            if (!ok) { if (pill != null) pill.Release(); return; }
            Feedback.Play(Cue.Pop);
            // the card presses, fades to Claimed, the reward flies
            var body = card.body;
            var g = UI.Group(body.gameObject);
            DOTween.Sequence().SetTarget(this)
                .Append(body.DOScale(0.97f, 0.1f))
                .Append(body.DOScale(1f, 0.25f).SetEase(Ease.OutBack))
                .Join(Tw.Fade(g, 0.6f, 0.15f))
                .AppendCallback(() => { Refresh(true); g.alpha = 1f; });
            if (pill != null) RewardFlight.Fly(card.chip.rt, pill, diamonds, 5, pill.Release);
            else app.Toast($"{Cap(reward.type)} ×{reward.amount} added", "icon_" + reward.type);
            if (m.ChestClaimable) DOVirtual.DelayedCall(0.9f, () => Tw.Pop(chestPill.transform, 1.15f, 0.4f)).SetTarget(this);
        }

        void OpenChest()
        {
            var m = Model;
            if (m == null || !m.ChestClaimable) return;
            coinPill.Hold(); diamondPill.Hold();
            m.OpenChest(out _);
            Feedback.Play(Cue.Win, 0.6f);
            Tw.SquashPop(chestIcon, null);
            RewardFlight.Fly(chestIcon, coinPill, false, 6, coinPill.Release);
            RewardFlight.Fly(chestIcon, diamondPill, true, 5, diamondPill.Release);
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
