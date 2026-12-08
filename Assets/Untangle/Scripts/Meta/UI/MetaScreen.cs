using DG.Tweening;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// Shared frame of Shop, Quests and Awards (Figma note "Unity import": same structure as 02 · Level Select).
    /// Fixed header (coin + diamond pills, title, Back) and a vertical ScrollRect whose Content is a Vertical Layout Group.
    /// Each content row has a "Body" child that does the A30/A33 rise-in, so the layout group is never fought.
    public abstract class MetaScreen : ScreenBase
    {
        [Header("Header (same as Level Select)")]
        [SerializeField] protected Button back;
        [SerializeField] protected CurrencyPill coinPill, diamondPill;

        [Header("Scroll")]
        [SerializeField] protected ScrollRect scroll;
        [SerializeField] protected RectTransform content;

        [Header("Motion (shared rules)")]
        [SerializeField] protected float riseStart = 0.42f, riseStep = 0.06f, riseDistance = 14f, riseDuration = 0.3f;

        bool listening;

        public override void Init(App a)
        {
            base.Init(a);
            UI.Bind(back, GoHome);
        }

        void GoHome() => app.Show(app.Home, Transition.PushRight);
        public override bool OnBack() { GoHome(); return true; }

        public override void OnShow()
        {
            MetaService.RefreshDay();
            if (!listening) { MetaService.Changed += OnMetaChanged; listening = true; }
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            coinPill.Refresh(false); diamondPill.Refresh(false);
            Refresh(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 1f;
            MetaMotion.RiseIn(content, this, riseStart, riseStep, riseDistance, riseDuration);
            PlayEnter();
        }

        public override void OnHide()
        {
            if (listening) { MetaService.Changed -= OnMetaChanged; listening = false; }
            DOTween.Kill(this);
            MetaMotion.Settle(content);
            OnLeave();
        }

        void OnDestroy() { if (listening) MetaService.Changed -= OnMetaChanged; }

        void OnMetaChanged() { if (gameObject.activeInHierarchy && !suppressRefresh) Refresh(true); }

        /// Set while a claim animation redraws its own card, so the Changed event doesn't redraw it a second time.
        protected bool suppressRefresh;

        /// Fill every row from MetaService.Model. animate = a value changed while the screen is open.
        protected abstract void Refresh(bool animate);
        /// Screen-specific entrance on top of the shared rise-in.
        protected virtual void PlayEnter() { }
        protected virtual void OnLeave() { }

        protected static MetaModel Model => MetaService.Model;
    }
}
