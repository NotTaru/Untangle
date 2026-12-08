using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Fake ads for the Editor and desktop builds: a full-screen overlay (Prefabs: UIPrefabs.adOverlay) that can be
    /// closed after a short countdown, and a grey bar where the banner will be. Always "ready"; rewarded is always earned.
    public sealed class PlaceholderAdProvider : IAdProvider
    {
        public const float Seconds = 3f;
        const float BannerDp = 50f;

        PlaceholderBanner bar;

        public void Init(AdConfig config) { }

        public bool InterstitialReady => App.I != null;
        public bool RewardedReady => App.I != null;

        public void ShowInterstitial(string placement, Action onClosed) => Show(placement, () => onClosed?.Invoke());
        public void ShowRewarded(string placement, Action<bool> onClosed) => Show(placement, () => onClosed?.Invoke(true));

        static void Show(string placement, Action onDone)
        {
            if (App.I == null) { onDone(); return; }
            var ad = UnityEngine.Object.Instantiate(App.I.Prefabs.adOverlay, App.I.Overlay);
            ad.name = "Ad · " + placement;
            ad.transform.SetAsLastSibling();
            var root = ad.gameObject;
            var g = ad.group; g.alpha = 0;
            ad.close.gameObject.SetActive(false);
            ad.countdown.text = "";
            Tw.Fade(g, 1, 0.2f).SetUpdate(true);

            float left = Seconds;
            bool done = false;
            void Finish()
            {
                if (done) return;
                done = true;
                Tw.Fade(g, 0, 0.2f).SetUpdate(true).OnComplete(() =>
                {
                    if (root) UnityEngine.Object.Destroy(root);
                    onDone();
                });
            }
            void TickDown()
            {
                if (!root) { if (!done) { done = true; onDone(); } return; }
                if (left > 0) { ad.countdown.text = $"Closes in {Mathf.CeilToInt(left)}"; left -= 1f; DG.Tweening.DOVirtual.DelayedCall(1f, TickDown, true); return; }
                ad.countdown.text = "";
                ad.close.gameObject.SetActive(true);
                UI.Bind(ad.close, Finish);
            }
            TickDown();
        }

        // ------------------------------------------------------------ banner

        public float BannerHeightDp => BannerDp;
        /// Canvas units stand in for dp: the UI is laid out on a 390-wide column, about the width of a phone in dp.
        public float PxPerDp => App.I != null && App.I.Canvas != null ? App.I.Canvas.scaleFactor : 1f;

        public void SetBanner(bool enabled, bool shown)
        {
            if (!enabled) { if (bar != null) UnityEngine.Object.Destroy(bar.gameObject); bar = null; return; }
            if (bar == null && App.I != null && App.I.Canvas != null) bar = PlaceholderBanner.Create((RectTransform)App.I.Canvas.transform, this);
            if (bar != null && bar.gameObject.activeSelf != shown) bar.gameObject.SetActive(shown);
        }
    }

    /// The grey "banner" bar of PlaceholderAdProvider. Sits on top of the UI at the bottom of the safe area,
    /// like a real banner does, and follows safe-area and size changes.
    public sealed class PlaceholderBanner : MonoBehaviour
    {
        PlaceholderAdProvider provider;
        RectTransform rt;

        internal static PlaceholderBanner Create(RectTransform canvasRoot, PlaceholderAdProvider p)
        {
            var go = new GameObject("Banner (placeholder)", typeof(RectTransform), typeof(Image));
            var b = go.AddComponent<PlaceholderBanner>();
            b.provider = p;
            b.rt = (RectTransform)go.transform;
            b.rt.SetParent(canvasRoot, false);
            b.rt.SetAsLastSibling();
            var img = go.GetComponent<Image>();
            img.color = new Color(0.25f, 0.25f, 0.28f, 0.85f);
            img.raycastTarget = true;   // a real banner swallows taps too

            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var lrt = (RectTransform)label.transform;
            lrt.SetParent(b.rt, false);
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            var t = label.GetComponent<TextMeshProUGUI>();
            var font = Resources.Load<TMP_FontAsset>("Fonts/Nunito-Bold SDF");
            if (font != null) t.font = font;
            t.text = "Banner ad (placeholder)";
            t.fontSize = 14; t.color = new Color(1, 1, 1, 0.8f);
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;

            b.Fit();
            return b;
        }

        void LateUpdate() => Fit();

        void Fit()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var sa = Screen.safeArea;
            float h = provider.BannerHeightDp * provider.PxPerDp;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, (sa.yMin + h) / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
