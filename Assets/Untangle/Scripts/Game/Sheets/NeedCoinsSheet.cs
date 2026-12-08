using DG.Tweening;
using TMPro;
using Untangle.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// 17b · Not enough coins: ways to get coins right here. A free video (+50, then a 3 min cooldown) and the A31 coin
    /// packs paid with diamonds.
    /// Getting coins closes the sheet; the player taps Undo / Hint again (nothing is spent for them).
    public class NeedCoinsSheet : SheetContent
    {
        public RectTransform coin;
        public TMP_Text line;

        [Header("Free video")]
        public RectTransform freeRow;
        public RectTransform freeIcon;
        public PricePill freePill;
        public CanvasGroup freeContent;

        [Header("Coin packs (MetaShopCatalog.Coins)")]
        public RectTransform[] packRows = new RectTransform[3];
        public PricePill[] packPills = new PricePill[3];
        public Image[] packFlash = new Image[3];

        bool busy;

        public override void OnOpen(App a)
        {
            base.OnOpen(a);
            UI.Bind(freePill.button, WatchForCoins);
            for (int i = 0; i < packPills.Length && i < MetaShopCatalog.Coins.Length; i++)
            {
                int k = i;
                packPills[i].Set(PricePill.Kind.Diamond, MetaShopCatalog.Coins[i].diamondPrice.ToString());
                UI.Bind(packPills[i].button, () => BuyCoins(k));
            }
            RefreshFree();
            SlideIn();
        }

        int freeState = -1;
        float tick;

        /// Free video row: green ad button, or grey clock + countdown during the cooldown (17c).
        void RefreshFree() => FreeCoinsButton.Show(freePill, freeContent, ref freeState);

        void Update()
        {
            tick -= Time.unscaledDeltaTime;
            if (tick > 0) return;
            tick = FreeCoinsButton.Tick;
            RefreshFree();
        }

        /// Rows slide in from the right, 80ms apart (same as the Get diamonds packs).
        void SlideIn()
        {
            var rows = new RectTransform[packRows.Length + 1];
            rows[0] = freeRow;
            packRows.CopyTo(rows, 1);
            for (int i = 0; i < rows.Length; i++)
            {
                var rt = rows[i];
                if (rt == null) continue;
                var to = rt.anchoredPosition;
                rt.anchoredPosition = to + new Vector2(420, 0);
                Tw.Anchor(rt, to, 0.4f).SetDelay(0.15f + i * 0.08f).SetEase(Ease.OutCubic);
            }
        }

        void WatchForCoins()
        {
            var m = MetaService.Model;
            if (busy || m == null || !m.FreeCoinsReady) return;
            if (!AdService.RewardedReady) { app.Toast("No video available right now. Try again soon."); return; }
            busy = true;
            AdService.ShowRewarded("free_coins_need_coins", earned =>
            {
                busy = false;
                if (!this) return;
                if (!earned || MetaService.Model == null) { RefreshFree(); return; }   // closed early or failed: no coins
                busy = true;
                RewardFlight.Grant(freeIcon, CurrencyPill.Showing(false), false, () => MetaService.Model.ClaimFreeCoins());
                DOVirtual.DelayedCall(0.3f, () => { if (this) Close(); });
            });
        }

        /// A31 rule: pay the diamond price, the row flashes mint, six coins fly to the coin pill. Not enough diamonds:
        /// Need more diamonds opens on top and this sheet stays.
        void BuyCoins(int i)
        {
            var m = MetaService.Model;
            if (busy || m == null) return;
            var p = MetaShopCatalog.Coins[i];
            var coins = CurrencyPill.Showing(false);
            var diamonds = CurrencyPill.Showing(true);
            if (coins != null) coins.Hold();
            if (!m.Buy(true, p.diamondPrice, new Reward(RewardType.Coins, p.coins)))
            {
                if (coins != null) coins.Release();
                Feedback.Play(Cue.Bonk, 0.6f);
                if (diamonds != null) diamonds.Bump();
                Shop.OpenDiamonds(p.coins.ToString("#,0") + " coins", p.diamondPrice);
                return;
            }
            busy = true;
            SpendFlash.Play(diamonds, p.diamondPrice, true);
            var flash = packFlash[i];
            if (flash != null)
            {
                flash.color = new Color(Palette.Mint.r, Palette.Mint.g, Palette.Mint.b, 0f);
                DOTween.Sequence().SetTarget(this).Append(Tw.Fade(flash, 0.25f, 0.12f)).Append(Tw.Fade(flash, 0f, 0.45f));
            }
            var from = packRows[i];
            DOVirtual.DelayedCall(0.2f, () =>
            {
                if (from == null) { if (coins != null) coins.Release(); return; }
                RewardFlight.Fly(from, coins, false, 6, () => { if (coins != null) coins.Release(); });
            });
            DOVirtual.DelayedCall(0.45f, () => { if (this) Close(); });
        }

        void OnDestroy() => DOTween.Kill(this);
    }
}
