using System;
using UnityEngine;

namespace Untangle.Game
{
    /// The only door between the game and ads. The game asks for an interstitial or a rewarded video and gets a
    /// callback when it's over; which SDK serves it is decided here (see IAdProvider).
    /// While an ad shows: Showing is true (board input and Back are blocked) and FMOD is muted.
    public static class AdService
    {
        /// dp kept free between the banner and the bottom of the UI, so taps near the toolbar don't land on the ad.
        public const float BannerGapDp = 8f;

        public static bool Showing { get; private set; }

        /// Remove ads: when it returns true, interstitials are skipped and the banner is hidden.
        /// Rewarded videos still play (the player chooses them). Not set = ads play.
        public static Func<bool> NoAds;

        static IAdProvider provider;
        static AdConfig config;
        static bool bannerOnScreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Showing = false; NoAds = null; provider = null; config = null; bannerOnScreen = false; }

        /// Called once by App.Awake.
        public static void Init()
        {
            if (provider != null) return;
            config = AdConfig.Load();
            if (config == null) { Debug.LogWarning("[Untangle] Ads: no Resources/AdConfig asset, using the placeholder"); config = ScriptableObject.CreateInstance<AdConfig>(); }

            bool device = Application.isMobilePlatform && !Application.isEditor;
            if (device && config.Current.HasAppKey) provider = new LevelPlayAdProvider();
            else
            {
                if (device) Debug.LogWarning("[Untangle] Ads: no app key for this platform in AdConfig, using the placeholder");
                provider = new PlaceholderAdProvider();
            }
            Debug.Log($"[Untangle] Ads: {provider.GetType().Name}");

            try { provider.Init(config); }
            catch (Exception e) { Debug.LogException(e); }
            RefreshBanner();
        }

        static bool NoAdsOn()
        {
            try { return NoAds != null && NoAds(); }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        public static void ShowInterstitial(string placement, Action onDone)
        {
            if (NoAdsOn()) { Debug.Log($"[Untangle] Ads: interstitial skipped (no ads) · {placement}"); onDone?.Invoke(); return; }
            if (Showing || provider == null || !provider.InterstitialReady)
            {
                Debug.Log($"[Untangle] Ads: interstitial not ready, skipped · {placement}");
                onDone?.Invoke();
                return;
            }
            Begin("interstitial", placement);
            provider.ShowInterstitial(placement, () => End(() => onDone?.Invoke()));
        }

        /// True when a rewarded video is loaded and can play now.
        public static bool RewardedReady => !Showing && provider != null && provider.RewardedReady;

        /// Rewarded video the player chose to watch. onDone(true) = grant the reward; false = no ad or not finished.
        /// Remove ads doesn't skip it.
        public static void ShowRewarded(string placement, Action<bool> onDone)
        {
            if (!RewardedReady)
            {
                Debug.Log($"[Untangle] Ads: rewarded not ready · {placement}");
                onDone?.Invoke(false);
                return;
            }
            Begin("rewarded", placement);
            provider.ShowRewarded(placement, earned =>
            {
                Debug.Log($"[Untangle] Ads: rewarded closed · {placement} · earned: {earned}");
                End(() => onDone?.Invoke(earned));
            });
        }

        static void Begin(string kind, string placement)
        {
            Showing = true;
            RefreshBanner();   // no banner over or under a full-screen ad
            Feedback.Duck(true, mute: true);
            Debug.Log($"[Untangle] Ads: show {kind} · {placement}");
        }

        static void End(Action then)
        {
            if (!Showing) return;   // a provider calling back twice
            Showing = false;
            RefreshBanner();
            Feedback.Duck(false);
            try { then(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ------------------------------------------------------------ banner

        // Rules: the banner shows only while the game screen is on top with nothing over it (no sheet: pause, win,
        // out of moves, mechanic intros...; no full-screen ad). Not on Home, Level Select, How to Play or the meta
        // screens. Never with Remove ads.
        static bool BannerEnabled => config != null && config.banner && provider != null && !NoAdsOn();

        /// Screen pixels to keep free at the bottom of the safe area for the banner (0 = no banner).
        /// Kept on every screen, even while the banner is hidden or loading, so the layout never jumps.
        public static float BannerReservePx
        {
            get
            {
                if (!BannerEnabled) return 0f;
                try { return (provider.BannerHeightDp + BannerGapDp) * provider.PxPerDp; }
                catch (Exception e) { Debug.LogException(e); return 0f; }
            }
        }

        /// App reports every frame whether the game screen is on top with no sheet over it.
        public static void SetBannerOnScreen(bool onScreen)
        {
            if (onScreen == bannerOnScreen) return;
            bannerOnScreen = onScreen;
            RefreshBanner();
        }

        /// Shows, hides or removes the banner to match the rules above. Call after AdConfig or Remove ads changes.
        /// App re-fits the safe area by itself when BannerReservePx changes.
        public static void RefreshBanner()
        {
            if (provider == null) return;
            bool enabled = BannerEnabled;
            try { provider.SetBanner(enabled, enabled && bannerOnScreen && !Showing); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
