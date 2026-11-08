using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// The shared sheet frame (Prefabs/Sheets/Sheet Frame*): scrim, safe-area holder and the white panel.
    /// Bottom sheets rise on a spring, centered ones pop in (A7); exits are the entrance reversed at ~70% duration.
    public class SheetView : MonoBehaviour
    {
        [SerializeField] Image scrim;
        [SerializeField] Button scrimButton;
        [SerializeField] RectTransform safeHolder;
        [SerializeField] RectTransform panel;
        [SerializeField] Button closeButton;
        [SerializeField] bool bottom = true;
        [SerializeField] bool closeOnScrim = true;

        [Header("Enter motion (Figma A7 · Pause · Sheet in)")]
        [Tooltip("Content rows that rise 14px and fade in one after another once the panel is up.")]
        [SerializeField] RectTransform[] reveal = new RectTransform[0];
        [SerializeField] float scrimDelay = 0.12f, scrimDuration = 0.3f;
        [SerializeField] float panelDelay = 0.15f, panelDuration = 0.55f, panelOvershoot = 0.5f;
        [SerializeField] float revealStart = 0.4f, revealStep = 0.06f, revealRise = 14f, revealDuration = 0.35f, revealFade = 0.25f;

        public RectTransform root => (RectTransform)transform;
        public RectTransform Panel => panel;
        public Image Scrim => scrim;
        public bool Bottom => bottom;

        public Action onClosed;
        /// When set, the X button, a tap on the scrim and the Back key run this instead of just closing.
        public Action onDismiss;

        App app;
        internal bool Closing { get; set; }

        public void Close() => app.CloseSheet(this, false);
        public void Dismiss() { if (Closing) return; if (onDismiss != null) onDismiss(); else Close(); }

        internal void Attach(App a, RectTransform safe)
        {
            app = a;
            FitSafeArea(safe);
            if (scrimButton != null && closeOnScrim) scrimButton.onClick.AddListener(Dismiss);
            if (closeButton != null) UI.Bind(closeButton, Dismiss);
        }

        internal void FitSafeArea(RectTransform safe)
        {
            safeHolder.anchorMin = safe.anchorMin; safeHolder.anchorMax = safe.anchorMax;
            safeHolder.offsetMin = safeHolder.offsetMax = Vector2.zero;
        }

        internal void PlayEnter()
        {
            float a = scrim.color.a;
            scrim.color = new Color(scrim.color.r, scrim.color.g, scrim.color.b, 0);
            Tw.Fade(scrim, a, scrimDuration).SetDelay(scrimDelay).SetEase(Ease.OutCubic);
            if (bottom)
            {
                // panel springs up from below the screen (~1% overshoot)
                var to = panel.anchoredPosition;
                panel.anchoredPosition = to + new Vector2(0, -(panel.sizeDelta.y + 60));
                Tw.Anchor(panel, to, panelDuration).SetDelay(panelDelay).SetEase(Ease.OutBack, panelOvershoot);
            }
            else
            {
                panel.localScale = Vector3.one * 0.9f;
                var g = UI.Group(panel.gameObject); g.alpha = 0;
                panel.DOScale(1f, 0.32f).SetEase(Ease.OutBack); Tw.Fade(g, 1, 0.2f);
            }
            for (int i = 0; i < reveal.Length; i++)
            {
                var item = reveal[i];
                if (item == null || !item.gameObject.activeSelf) continue;
                var g = UI.Group(item.gameObject); g.alpha = 0;
                var rest = item.anchoredPosition;
                item.anchoredPosition = rest + new Vector2(0, -revealRise);
                float d = revealStart + i * revealStep;
                Tw.Anchor(item, rest, revealDuration).SetDelay(d).SetEase(Ease.OutCubic);
                Tw.Fade(g, 1, revealFade).SetDelay(d).SetEase(Ease.OutCubic);
            }
        }

        /// Sheets can be destroyed mid-animation (instant close, screen change): stop every tween that targets them.
        void OnDestroy()
        {
            if (!Application.isPlaying) return;
            foreach (var c in GetComponentsInChildren<Component>(true)) if (c != null) DOTween.Kill(c);
        }

        internal void PlayExit(Action done)
        {
            Tw.Fade(scrim, 0f, 0.25f);
            if (bottom) Tw.Anchor(panel, panel.anchoredPosition + new Vector2(0, -(panel.sizeDelta.y + 60)), 0.27f).SetEase(Ease.InCubic).OnComplete(() => done());
            else { panel.DOScale(0.92f, 0.24f).SetEase(Ease.InCubic); Tw.Fade(UI.Group(panel.gameObject), 0f, 0.24f).OnComplete(() => done()); }
        }
    }
}
