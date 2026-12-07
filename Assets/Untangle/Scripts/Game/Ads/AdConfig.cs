using System;
using UnityEngine;

namespace Untangle.Game
{
    /// Ad settings, edited in the Inspector: Assets/Untangle/Resources/AdConfig.asset.
    /// The IDs come from the LevelPlay dashboard (app key on the Apps page, ad unit IDs on the Ad units page).
    /// They are not secret: they ship inside the app.
    [CreateAssetMenu(menuName = "Untangle/Ad Config", fileName = "AdConfig")]
    public class AdConfig : ScriptableObject
    {
        [Serializable]
        public class Ids
        {
            public string appKey = "2a4787a8d";
            public string interstitial = "k7mjidixjax5xkcc";
            public string rewarded = "jd6qoa4e6li1vye9";
            public string banner = "nfp4g6inuumjzhlx";

            public bool HasAppKey => !string.IsNullOrWhiteSpace(appKey);
        }

        public Ids android = new Ids();
        public Ids ios = new Ids();

        [Tooltip("Bottom banner on every screen. The UI moves up above it. Remove ads turns it off.")]
        public bool banner = true;

        [Tooltip("Opens LevelPlay's test suite after start-up. Development builds only; ignored in release builds.")]
        public bool testSuite;

        public Ids Current => Application.platform == RuntimePlatform.IPhonePlayer ? ios : android;

        public static AdConfig Load() => Resources.Load<AdConfig>("AdConfig");
    }
}
