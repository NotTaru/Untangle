using DG.Tweening;
using TMPro;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// 31 · Shop. Starter Pack (24h from the first visit), Remove ads, tool packs, Tool box, coins (free video every 3 min + diamond packs)
    /// and diamonds (real money). Real-money items grant at once until Unity IAP (M4). Prices: MetaShopCatalog.
    public class ShopScreen : MetaScreen
    {
        [Header("Starter Pack")]
        [SerializeField] RectTransform starterRow;
        [SerializeField] RectTransform starterCard, starterBadge, starterMochi;
        [SerializeField] TMP_Text starterTimer, starterWas;
        [SerializeField] PillButton starterBuy;

        [Header("Remove ads")]
        [SerializeField] PricePill removeAdsPill;

        [Header("Tools (Undo, Hint, Eraser) and Tool box")]
        [SerializeField] RectTransform[] toolCards = new RectTransform[3];
        [SerializeField] RectTransform[] toolCounts = new RectTransform[3];
        [SerializeField] PricePill[] toolPills = new PricePill[3];
        [SerializeField] PricePill toolBoxPill;

        [Header("Coins")]
        [SerializeField] PricePill freePill;
        [SerializeField] TMP_Text freeLine;
        [SerializeField] RectTransform freeIcon;
        [SerializeField] CanvasGroup freeContent;   // icon, "+50" and line: fade while the video cools down
        [SerializeField] RectTransform[] coinRows = new RectTransform[3];
        [SerializeField] Image[] coinRowFlash = new Image[3];
        [SerializeField] PricePill[] coinPills = new PricePill[3];

        [Header("Diamonds")]
        [SerializeField] RectTransform[] diamondRows = new RectTransform[3];
        [SerializeField] PricePill[] diamondPills = new PricePill[3];

        [Header("Footer")]
        [SerializeField] Button restore;

        [Header("A30 · Shop open")]
        [SerializeField] float starterFrom = 0.92f, toolFrom = 0.85f, buyBreathAt = 1.5f;

        float tick, freeTick;
        int freeState = -1;

        public override void Init(App a)
        {
            base.Init(a);
            starterBuy.Bind(BuyStarter);
            UI.Bind(removeAdsPill.button, BuyRemoveAds);
            for (int i = 0; i < toolPills.Length; i++) { int k = i; UI.Bind(toolPills[i].button, () => BuyTool(k)); }
            UI.Bind(toolBoxPill.button, BuyToolBox);
            UI.Bind(freePill.button, WatchForCoins);
            for (int i = 0; i < coinPills.Length; i++) { int k = i; UI.Bind(coinPills[i].button, () => BuyCoins(k)); }
            for (int i = 0; i < diamondPills.Length; i++) { int k = i; UI.Bind(diamondPills[i].button, () => BuyDiamonds(k)); }
            UI.Bind(restore, () => app.Toast("Nothing to restore yet (store not connected)"));

            starterWas.text = MetaShopCatalog.StarterWasPrice;
            starterBuy.Text = "Buy · " + MetaShopCatalog.StarterPrice;
            for (int i = 0; i < toolPills.Length; i++)
            {
                var t = MetaShopCatalog.Tools[i];
                toolPills[i].Set(t.diamonds ? PricePill.Kind.Diamond : PricePill.Kind.Coin, t.price.ToString());
            }
            toolBoxPill.Set(PricePill.Kind.Diamond, MetaShopCatalog.ToolBoxPrice.ToString());
            for (int i = 0; i < coinPills.Length; i++) coinPills[i].Set(PricePill.Kind.Diamond, MetaShopCatalog.Coins[i].diamondPrice.ToString());
            for (int i = 0; i < diamondPills.Length && i < Economy.DiamondPacks.Length; i++) diamondPills[i].Set(PricePill.Kind.Money, Economy.DiamondPacks[i].price);
        }

        public override void OnShow()
        {
            Model?.OnShopOpened();   // first visit starts the Starter Pack timer
            base.OnShow();
        }

        protected override void Refresh(bool animate)
        {
            var m = Model;
            if (m == null) return;
            var st = m.Starter;
            bool showStarter = st == StarterStatus.Running || st == StarterStatus.NotStarted;
            if (starterRow.gameObject.activeSelf != showStarter) { starterRow.gameObject.SetActive(showStarter); LayoutRebuilder.MarkLayoutForRebuild(content); }
            UpdateTimer();
            if (m.State.noAds) removeAdsPill.Set(PricePill.Kind.Claimed, "Owned");
            else removeAdsPill.Set(PricePill.Kind.Money, MetaShopCatalog.RemoveAdsPrice);
            freeLine.text = $"A new video every {MetaConfig.FreeCoinsCooldownSeconds / 60} minutes";
            FreeCoinsButton.Show(freePill, freeContent, ref freeState);
        }

        void Update()
        {
            freeTick -= Time.unscaledDeltaTime;
            if (freeTick <= 0 && Model != null) { freeTick = FreeCoinsButton.Tick; FreeCoinsButton.Show(freePill, freeContent, ref freeState); }
            tick -= Time.unscaledDeltaTime;
            if (tick > 0) return;
            tick = 1f;
            if (Model == null) return;
            UpdateTimer();
            if (starterRow.gameObject.activeSelf && Model.Starter == StarterStatus.Expired) Refresh(true);
        }

        void UpdateTimer()
        {
            if (Model != null && starterRow.gameObject.activeSelf) starterTimer.text = "Ends in " + MetaText.Clock(Model.StarterRemaining);
        }

        // ------------------------------------------------------------ A30 · open

        protected override void PlayEnter()
        {
            var k = 1;   // the Starter Pack is the 2nd row (after the heading)
            float d = riseStart + k * riseStep;
            if (starterRow.gameObject.activeSelf)
            {
                starterCard.localScale = Vector3.one * starterFrom;
                starterCard.DOScale(1f, 0.55f).SetDelay(d).SetEase(MetaMotion.Spring).SetTarget(this);
                starterBadge.localScale = Vector3.zero;
                DOTween.Sequence().SetTarget(this).AppendInterval(d + 0.3f)
                    .Append(starterBadge.DOScale(1f, 0.4f).SetEase(MetaMotion.Bouncy))
                    .Append(starterBadge.DOPunchRotation(new Vector3(0, 0, 10), 0.45f, 6));
                starterMochi.localRotation = Quaternion.identity;
                DOTween.Sequence().SetTarget(this).AppendInterval(d + 0.45f)
                    .Append(starterMochi.DOLocalRotate(new Vector3(0, 0, 6), 0.2f).SetEase(Ease.InOutSine))
                    .Append(starterMochi.DOLocalRotate(new Vector3(0, 0, -4), 0.25f).SetEase(Ease.InOutSine))
                    .Append(starterMochi.DOLocalRotate(Vector3.zero, 0.2f).SetEase(Ease.InOutSine));
                var buy = starterBuy.transform;
                buy.localScale = Vector3.one;
                buy.DOScale(1.04f, 0.3f).SetDelay(buyBreathAt).SetLoops(4, LoopType.Yoyo).SetEase(Ease.InOutSine).SetTarget(this);
            }
            for (int i = 0; i < toolCards.Length; i++)
            {
                toolCards[i].localScale = Vector3.one * toolFrom;
                toolCards[i].DOScale(1f, 0.5f).SetDelay(riseStart + 5 * riseStep + i * 0.06f).SetEase(MetaMotion.Spring).SetTarget(this);
            }
        }

        protected override void OnLeave()
        {
            starterCard.localScale = Vector3.one; starterBadge.localScale = Vector3.one; starterMochi.localRotation = Quaternion.identity;
            starterBuy.transform.localScale = Vector3.one;
            foreach (var c in toolCards) c.localScale = Vector3.one;
        }

        // ------------------------------------------------------------ purchases

        void BuyStarter()
        {
            var m = Model;
            if (m == null) return;
            if (m.Starter == StarterStatus.Bought || m.Starter == StarterStatus.Expired) { app.Toast("This offer has ended"); Refresh(true); return; }
            coinPill.Hold(); diamondPill.Hold();
            m.BuyStarter(MetaShopCatalog.Starter);
            RewardFlight.Fly(starterCard, coinPill, false, 6, coinPill.Release);
            RewardFlight.Fly(starterCard, diamondPill, true, 5, diamondPill.Release);
            Feedback.Play(Cue.Win, 0.6f);
            app.Toast("Starter Pack added · no more ads");
        }

        void BuyRemoveAds()
        {
            var m = Model;
            if (m == null || m.State.noAds) return;
            m.GrantPurchase(true);
            Tw.Pop(removeAdsPill.transform, 1.12f, 0.3f);
            Feedback.Play(Cue.Unlock);
            app.Toast("Ads removed (placeholder purchase)");
        }

        void BuyTool(int i)
        {
            var t = MetaShopCatalog.Tools[i];
            if (!Pay(t.diamonds, t.price, t.label + " pack", new Reward(t.tool, t.count))) return;
            Tw.Pop(toolCounts[i], 1.3f, 0.35f);
            Tw.Pop(toolCards[i], 1.05f, 0.3f);
            app.Toast($"{t.label} ×{t.count} added", "icon_" + t.tool);
        }

        void BuyToolBox()
        {
            int n = MetaShopCatalog.ToolBoxEach;
            if (!Pay(true, MetaShopCatalog.ToolBoxPrice, "Tool box",
                new Reward(RewardType.Undo, n), new Reward(RewardType.Hint, n), new Reward(RewardType.Eraser, n))) return;
            Tw.Pop(toolBoxPill.transform, 1.1f, 0.3f);
            app.Toast($"Tool box added · {n} of each", "icon_gift");
        }

        /// Soft-currency purchase. Not enough: the existing "need coins / diamonds" sheets open, as in a level.
        bool Pay(bool diamonds, int price, string what, params Reward[] gives)
        {
            var m = Model;
            if (m == null) return false;
            if (!m.Buy(diamonds, price, gives))
            {
                Feedback.Play(Cue.Bonk, 0.6f);
                (diamonds ? diamondPill : coinPill).Bump();
                if (diamonds) Shop.OpenDiamonds(what, price); else Shop.NeedCoins(what, price);
                return false;
            }
            SpendFlash.Play(diamonds ? diamondPill : coinPill, price, diamonds);
            return true;
        }

        void WatchForCoins()
        {
            if (Model == null || !Model.FreeCoinsReady) return;
            if (!AdService.RewardedReady) { app.Toast("No video available right now. Try again soon."); return; }
            AdService.ShowRewarded("free_coins", earned =>
            {
                if (!earned || Model == null) return;   // closed early or failed: no coins
                RewardFlight.Grant(freeIcon, coinPill, false, () => Model.ClaimFreeCoins());
            });
        }

        /// A31: the pack's diamond price is paid, the row flashes mint, six coins fly to the coin pill.
        void BuyCoins(int i)
        {
            var p = MetaShopCatalog.Coins[i];
            var m = Model;
            if (m == null) return;
            coinPill.Hold();
            bool ok = Pay(true, p.diamondPrice, p.coins.ToString("#,0") + " coins", new Reward(RewardType.Coins, p.coins));
            if (!ok) { coinPill.Release(); return; }
            var flash = coinRowFlash[i];
            flash.color = new Color(Palette.Mint.r, Palette.Mint.g, Palette.Mint.b, 0f);
            DOTween.Sequence().SetTarget(this).Append(Tw.Fade(flash, 0.25f, 0.12f)).Append(Tw.Fade(flash, 0f, 0.45f));
            DOVirtual.DelayedCall(0.2f, () => RewardFlight.Fly(coinRows[i], coinPill, false, 6, coinPill.Release));
        }

        void BuyDiamonds(int i)
        {
            if (Model == null || i >= Economy.DiamondPacks.Length) return;
            int amount = Economy.DiamondPacks[i].amount;
            RewardFlight.Grant(diamondRows[i], diamondPill, true, () => Model.GrantPurchase(false, new Reward(RewardType.Diamonds, amount)));
            app.Toast($"+{amount} diamonds (placeholder purchase)", "icon_diamond");
        }
    }
}
