using System;
using DG.Tweening;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace Untangle.Game
{
    /// Real ads through Unity LevelPlay (package com.unity.services.levelplay, SDK 9.x ad-unit API).
    /// Start: LevelPlay.Init(appKey) -> OnInitSuccess -> create the interstitial, rewarded and banner ads and load them.
    /// An interstitial/rewarded ad is loaded again after every show; a failed load is retried after 2, 4, 8 ... 60 seconds.
    /// The banner is retried that way only until its first load: after that its own auto-refresh takes over.
    /// LevelPlay posts its callbacks to the Unity main thread, so UI can be touched from them.
    /// Placement names are only logged: placements aren't set up in the dashboard, so the ad units' defaults apply.
    public sealed class LevelPlayAdProvider : IAdProvider
    {
        const float RetryMin = 2f, RetryMax = 60f;
        /// OnAdRewarded may arrive after OnAdClosed: wait this long for it before deciding "not earned".
        const float RewardWait = 1f;
        const float DefaultBannerDp = 50f;

        AdConfig.Ids ids;
        bool testSuite;
        bool adaptiveBanner;
        bool initialized;
        float initRetry = RetryMin;

        LevelPlayInterstitialAd interstitial;
        float interstitialRetry = RetryMin;
        Action interstitialDone;

        LevelPlayRewardedAd rewarded;
        float rewardedRetry = RetryMin;
        Action<bool> rewardedDone;
        bool rewardEarned;

        LevelPlayBannerAd banner;
        LevelPlayAdSize bannerSize;
        float bannerDp = DefaultBannerDp;
        float bannerRetry = RetryMin;
        bool bannerEnabled, bannerShown;   // what AdService wants
        bool bannerLoaded;                 // first ad arrived (it loads hidden)
        bool bannerDisplayed;              // what we last told the SDK: ShowAd or HideAd
        float pxPerDp = -1f;

        public void Init(AdConfig config)
        {
            ids = config.Current;
            testSuite = config.testSuite && Debug.isDebugBuild;
            adaptiveBanner = config.adaptiveBanner;
            // The banner size is read in CreateBanner: LevelPlay refuses adaptive sizes before it's ready.
            // Until then the UI keeps the standard 50 dp free (bannerDp's starting value).

            LevelPlay.OnInitSuccess += OnInitSuccess;
            LevelPlay.OnInitFailed += OnInitFailed;
            if (testSuite) LevelPlay.SetMetaData("is_test_suite", "enable");
            StartSdk();
        }

        void StartSdk()
        {
            Debug.Log("[Untangle] Ads: LevelPlay init");
            LevelPlay.Init(ids.appKey);
        }

        void OnInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning($"[Untangle] Ads: LevelPlay init failed ({error}), retrying in {initRetry:0}s");
            Retry(ref initRetry, StartSdk);
        }

        void OnInitSuccess(LevelPlayConfiguration sdkConfig)
        {
            if (initialized) return;
            initialized = true;
            Debug.Log("[Untangle] Ads: LevelPlay ready");

            if (!string.IsNullOrWhiteSpace(ids.interstitial))
            {
                interstitial = new LevelPlayInterstitialAd(ids.interstitial);
                interstitial.OnAdLoaded += _ => interstitialRetry = RetryMin;
                interstitial.OnAdLoadFailed += e => { Debug.LogWarning($"[Untangle] Ads: interstitial load failed ({e}), retry in {interstitialRetry:0}s"); Retry(ref interstitialRetry, () => interstitial?.LoadAd()); };
                interstitial.OnAdClosed += _ => InterstitialOver();
                interstitial.OnAdImpressionDataReady += OnImpression;
                interstitial.OnAdDisplayFailed += (_, e) => { Debug.LogWarning($"[Untangle] Ads: interstitial display failed ({e})"); InterstitialOver(); };
                interstitial.LoadAd();
            }

            if (!string.IsNullOrWhiteSpace(ids.rewarded))
            {
                rewarded = new LevelPlayRewardedAd(ids.rewarded);
                rewarded.OnAdLoaded += _ => rewardedRetry = RetryMin;
                rewarded.OnAdLoadFailed += e => { Debug.LogWarning($"[Untangle] Ads: rewarded load failed ({e}), retry in {rewardedRetry:0}s"); Retry(ref rewardedRetry, () => rewarded?.LoadAd()); };
                rewarded.OnAdRewarded += (_, r) =>
                {
                    rewardEarned = true;
                    Debug.Log($"[Untangle] Ads: reward confirmed ({r?.Name} x{r?.Amount})");
                };
                rewarded.OnAdClosed += _ =>
                {
                    if (rewardEarned) RewardedOver();
                    else DOVirtual.DelayedCall(RewardWait, RewardedOver, true);
                };
                rewarded.OnAdDisplayFailed += (_, e) => { Debug.LogWarning($"[Untangle] Ads: rewarded display failed ({e})"); RewardedOver(); };
                rewarded.OnAdImpressionDataReady += OnImpression;
                rewarded.LoadAd();
            }

            if (bannerEnabled) CreateBanner();
            if (testSuite) LevelPlay.LaunchTestSuite();
        }

        /// Impression-level revenue, from each ad's OnAdImpressionDataReady (banner refreshes included). Needs Ad
        /// Revenue Measurement on in the LevelPlay dashboard: when it's off, this never runs (or revenue is empty)
        /// and the ads still play normally.
        void OnImpression(LevelPlayImpressionData d)
        {
            if (d == null) return;
            var info = new AdImpressionInfo
            {
                platform = "ironSource",
                network = d.AdNetwork,
                format = d.AdFormat,
                adUnit = d.MediationAdUnitName,
                placement = d.Placement,
                revenue = d.Revenue,
                precision = d.Precision,
            };
            Debug.Log($"[Untangle] Ads: impression {info.format} · {info.network} · revenue {(info.revenue.HasValue ? info.revenue.Value.ToString("0.######") : "none")} USD ({info.precision})");
            GameSignals.RaiseAdImpression(info);
        }

        // ------------------------------------------------------------ interstitial

        public bool InterstitialReady => interstitial != null && interstitial.IsAdReady();

        public void ShowInterstitial(string placement, Action onClosed)
        {
            if (!InterstitialReady) { onClosed?.Invoke(); return; }
            interstitialDone = onClosed;
            interstitial.ShowAd();
        }

        void InterstitialOver()
        {
            var done = interstitialDone;
            interstitialDone = null;
            interstitial?.LoadAd();
            done?.Invoke();
        }

        // ------------------------------------------------------------ rewarded

        public bool RewardedReady => rewarded != null && rewarded.IsAdReady();

        public void ShowRewarded(string placement, Action<bool> onClosed)
        {
            if (!RewardedReady) { onClosed?.Invoke(false); return; }
            rewardEarned = false;
            rewardedDone = onClosed;
            rewarded.ShowAd();
        }

        void RewardedOver()
        {
            var done = rewardedDone;
            if (done == null) return;   // already reported (closed + delayed check)
            rewardedDone = null;
            bool earned = rewardEarned;
            rewardEarned = false;
            rewarded?.LoadAd();
            done(earned);
        }

        // ------------------------------------------------------------ banner

        public float BannerHeightDp => bannerDp;

        public float PxPerDp
        {
            get
            {
                if (pxPerDp <= 0f) pxPerDp = ReadPxPerDp();
                return pxPerDp;
            }
        }

        public void SetBanner(bool enabled, bool shown)
        {
            bannerEnabled = enabled;
            bannerShown = shown;
            if (!enabled)
            {
                if (banner != null) { banner.DestroyAd(); banner = null; }
                bannerLoaded = bannerDisplayed = false;
                return;
            }
            if (initialized && banner == null) CreateBanner();
            ApplyBanner();
        }

        /// Shows or hides the loaded banner when the wanted state changed. A hidden banner doesn't refresh.
        void ApplyBanner()
        {
            if (banner == null || !bannerLoaded || bannerShown == bannerDisplayed) return;
            bannerDisplayed = bannerShown;
            try
            {
                if (bannerShown) { banner.ShowAd(); banner.ResumeAutoRefresh(); }
                else { banner.HideAd(); banner.PauseAutoRefresh(); }
            }
            catch (Exception e) { Debug.LogWarning("[Untangle] Ads: banner show/hide failed · " + e.Message); }
        }

        void CreateBanner()
        {
            if (banner != null || string.IsNullOrWhiteSpace(ids.banner)) return;
            try
            {
                if (bannerSize == null) ReadBannerSize();   // only allowed once LevelPlay is ready
                var cfg = new LevelPlayBannerAd.Config.Builder()
                    .SetSize(bannerSize)
                    .SetPosition(LevelPlayBannerPosition.BottomCenter)
                    .SetDisplayOnLoad(false)   // the game decides when it shows (ApplyBanner)
                    .SetRespectSafeArea(true)
                    .Build();
                banner = new LevelPlayBannerAd(ids.banner, cfg);
                bannerLoaded = bannerDisplayed = false;
                banner.OnAdImpressionDataReady += OnImpression;
                banner.OnAdLoaded += _ =>
                {
                    if (bannerLoaded) return;   // later loads are the banner's own refreshes
                    bannerLoaded = true;
                    bannerRetry = RetryMin;
                    Debug.Log("[Untangle] Ads: banner loaded");
                    bannerDisplayed = !bannerShown;   // force the first Show/Hide (and pause refresh while hidden)
                    ApplyBanner();
                };
                banner.OnAdLoadFailed += e =>
                {
                    if (bannerLoaded) { Debug.Log($"[Untangle] Ads: banner refresh failed ({e}), the banner retries by itself"); return; }
                    Debug.LogWarning($"[Untangle] Ads: banner load failed ({e}), retry in {bannerRetry:0}s");
                    Retry(ref bannerRetry, () => { if (banner != null && !bannerLoaded) banner.LoadAd(); });
                };
                banner.LoadAd();
            }
            catch (Exception e)
            {
                // a banner problem is logged and dropped: it must never stop the rest of start-up
                Debug.LogWarning("[Untangle] Ads: banner couldn't be created · " + e.Message);
                banner = null;
            }
        }

        /// Standard 320x50 banner, or with AdConfig > Adaptive Banner on: as wide as the screen, 50 dp tall on phones,
        /// 90 on tablets. Called after LevelPlay is ready; an empty adaptive size (height 0) falls back to 320x50.
        void ReadBannerSize()
        {
            if (!adaptiveBanner)
            {
                bannerSize = LevelPlayAdSize.BANNER;   // standard 320x50 (AdConfig > Adaptive Banner off)
                bannerDp = DefaultBannerDp;
                Debug.Log("[Untangle] Ads: banner 320x50");
                return;
            }
            try
            {
                var size = LevelPlayAdSize.CreateAdaptiveAdSize();
                int h = size != null ? size.Height : 0;
                if (h > 0) { bannerSize = size; bannerDp = h; }
                else { bannerSize = LevelPlayAdSize.BANNER; bannerDp = DefaultBannerDp; }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Untangle] Ads: adaptive banner size unavailable, using 320x50 · " + e.Message);
                bannerSize = LevelPlayAdSize.BANNER;
                bannerDp = DefaultBannerDp;
            }
            Debug.Log($"[Untangle] Ads: banner height {bannerDp} dp");
        }

        /// Screen pixels per dp. Unity may render below the panel's resolution, so the density is scaled by
        /// Unity's width over the panel's width.
        static float ReadPxPerDp()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var res = activity.Call<AndroidJavaObject>("getResources"))
                using (var metrics = res.Call<AndroidJavaObject>("getDisplayMetrics"))
                {
                    float density = metrics.Get<float>("density");
                    int panelWidth = Mathf.Min(metrics.Get<int>("widthPixels"), metrics.Get<int>("heightPixels"));
                    int unityWidth = Mathf.Min(Screen.width, Screen.height);
                    float scale = panelWidth > 0 ? unityWidth / (float)panelWidth : 1f;
                    if (density > 0f) return density * scale;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Untangle] Ads: display density unavailable · " + e.Message); }
#endif
            // iOS points and the fallback: estimate from the screen's dpi (160 dpi = 1 dp per pixel).
            return Screen.dpi > 0 ? Screen.dpi / 160f : 1f;
        }

        // ------------------------------------------------------------ helpers

        /// Runs action after delay, then doubles delay for next time (capped).
        static void Retry(ref float delay, Action action)
        {
            float d = delay;
            delay = Mathf.Min(delay * 2f, RetryMax);
            DOVirtual.DelayedCall(d, () =>
            {
                try { action(); }
                catch (Exception e) { Debug.LogException(e); }
            }, true);
        }
    }
}
