using System;

namespace Untangle.Game
{
    /// Where ads come from. AdService picks one at start-up:
    /// LevelPlayAdProvider on Android/iOS devices, PlaceholderAdProvider in the Editor and on desktop.
    /// Each Show call must run its callback exactly once, when the ad is gone (closed or failed).
    public interface IAdProvider
    {
        void Init(AdConfig config);

        bool InterstitialReady { get; }
        bool RewardedReady { get; }

        void ShowInterstitial(string placement, Action onClosed);
        /// earned = true only when the network confirmed the reward (video watched to the end).
        void ShowRewarded(string placement, Action<bool> onClosed);

        /// enabled = the game has a banner at all (off = Remove ads, or banner disabled in AdConfig): off destroys it.
        /// shown = it may be on screen now (game screen on top, no sheet or full-screen ad over it).
        /// Called again whenever either changes; the provider ignores repeats.
        void SetBanner(bool enabled, bool shown);
        /// Banner height in dp (Android) / points (iOS) / canvas units (placeholder).
        float BannerHeightDp { get; }
        /// Screen pixels per dp, used to turn the banner height into the space the UI must leave free.
        float PxPerDp { get; }
    }
}
