using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    public enum Transition { None, Fade, SlideFromRight, PushLeft, PushRight, Dissolve }

    /// Root of the game, placed in Main.unity. The canvas, safe area, screens and every sheet are hand-built prefabs;
    /// App owns navigation, the sheet stack, toasts and the currency spend effect.
    public class App : MonoBehaviour
    {
        public static App I { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => I = null;
        void OnDestroy() { if (I == this) I = null; DOTween.KillAll(); }
        // the interstitial clock survives the app being closed (AdService.InterstitialBreak)
        void OnApplicationPause(bool paused) { if (paused) AdService.SavePlayTime(); }
        void OnApplicationQuit() => AdService.SavePlayTime();

        [Header("Canvas")]
        [SerializeField] Canvas canvas;
        [SerializeField] CanvasScaler scaler;
        [SerializeField] RectTransform safe;
        [SerializeField] RectTransform column;     // 390-wide, safe-area column holding the screens
        [SerializeField] RectTransform overlay;    // sheets / popups / ads
        [SerializeField] RectTransform toasts;

        [Header("Screens (children of Column)")]
        [SerializeField] HomeScreen home;
        [SerializeField] LevelSelectScreen levelSelect;
        [SerializeField] HowToPlayScreen howTo;
        [SerializeField] GameScreen game;

        [Header("Prefabs")]
        [SerializeField] UIPrefabs prefabs;

        public Canvas Canvas => canvas;
        public RectTransform Column => column;
        public RectTransform Overlay => overlay;
        public RectTransform Toasts => toasts;
        public UIPrefabs Prefabs => prefabs;
        public HomeScreen Home => home;
        public LevelSelectScreen LevelSelect => levelSelect;
        public HowToPlayScreen HowTo => howTo;
        public GameScreen Game => game;

        ScreenBase current;
        readonly List<SheetView> sheets = new List<SheetView>();
        Rect lastSafe; Vector2Int lastSize; float lastBanner;

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = 60;
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly).SetCapacity(500, 100);
            Feedback.Init();
            AdService.Init();
            ApplySafeArea();

            foreach (ScreenBase s in new ScreenBase[] { home, levelSelect, howTo, game })
            {
                s.Init(this);
                s.gameObject.SetActive(false);
            }
            Show(home, Transition.None);

            // "Play test" from the Level Editor jumps straight into a level
            int test = PlayerPrefs.GetInt("untangle.testLevel", 0);
            if (test > 0) { PlayerPrefs.DeleteKey("untangle.testLevel"); PlayerPrefs.Save(); if (Levels.Exists(test)) StartLevel(test, Transition.None); }
        }

        void Update()
        {
            // the banner stays up under sheets too: every hide/show resizes the Android window, which stutters
            AdService.SetBannerOnScreen(current == game);
            if (Screen.safeArea != lastSafe || lastSize.x != Screen.width || lastSize.y != Screen.height
                || Mathf.Abs(AdService.BannerReservePx - lastBanner) > 0.5f) ApplySafeArea();
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) Back();
            if (current == game) game.Tick(Time.unscaledDeltaTime);
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea; lastSize = new Vector2Int(Screen.width, Screen.height);
            lastBanner = AdService.BannerReservePx;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            // narrow phones match width (390 wide column), wide screens match height
            scaler.matchWidthOrHeight = (Screen.width / (float)Screen.height) > 390f / 844f ? 1f : 0f;
            var sa = Screen.safeArea;
            // the bottom banner (and a small gap) sits under the UI, never on top of it
            float bottom = Mathf.Min(sa.yMin + lastBanner, sa.yMax - 1f);
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, bottom / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            foreach (var s in sheets) s.FitSafeArea(safe);
        }

        public void Back()
        {
            if (AdService.Showing) return;   // ads can't be skipped with Back
            if (sheets.Count > 0) { sheets[sheets.Count - 1].Dismiss(); return; }
            if (current != null && current.OnBack()) return;
        }

        // ------------------------------------------------------------ navigation

        public void Show(ScreenBase next, Transition t)
        {
            CloseAllSheets(true);
            var prev = current;
            current = next;
            next.gameObject.SetActive(true);
            next.root.SetAsLastSibling();
            next.group.alpha = 1; next.root.anchoredPosition = Vector2.zero;
            next.group.blocksRaycasts = false;
            next.OnShow();
            Feedback.Music(next == game ? Cue.MusicGame : Cue.MusicMenu);
            Feedback.Duck(false);
            if (prev != null && prev != next && (t == Transition.SlideFromRight || t == Transition.PushLeft || t == Transition.PushRight))
                Feedback.Play(Cue.Swipe, 0.7f);
            float d = t == Transition.Fade ? 0.5f : 0.4f;
            void Done() { next.group.blocksRaycasts = true; if (prev != null && prev != next) { prev.OnHide(); prev.gameObject.SetActive(false); prev.root.anchoredPosition = Vector2.zero; prev.group.alpha = 1; } }
            if (t == Transition.None || prev == null || prev == next) { Done(); return; }
            prev.group.blocksRaycasts = false;
            // Screens have no background of their own (the gradient is shared in Main.unity), so the outgoing
            // screen must fade away rather than sit visible underneath the incoming one.
            switch (t)
            {
                case Transition.Fade:
                case Transition.Dissolve:
                    // fade through the background: old screen out first, then the new one in
                    next.group.alpha = 0;
                    DOTween.Sequence()
                        .Append(Tw.Fade(prev.group, 0, d * 0.4f).SetEase(Ease.OutQuad))
                        .Append(Tw.Fade(next.group, 1, d * 0.6f).SetEase(Ease.OutCubic))
                        .OnComplete(Done);
                    break;
                case Transition.SlideFromRight:
                    next.root.anchoredPosition = new Vector2(420, 0);
                    Tw.Fade(prev.group, 0, d * 0.5f).SetEase(Ease.OutQuad);
                    Tw.Anchor(next.root, Vector2.zero, d).SetEase(Ease.OutCubic).OnComplete(Done);
                    break;
                case Transition.PushLeft:
                case Transition.PushRight:
                    float dir = t == Transition.PushLeft ? 1 : -1;
                    next.root.anchoredPosition = new Vector2(420 * dir, 0);
                    Tw.Anchor(prev.root, new Vector2(-420 * dir, 0), d).SetEase(Ease.InOutCubic);
                    Tw.Anchor(next.root, Vector2.zero, d).SetEase(Ease.InOutCubic).OnComplete(Done);
                    break;
            }
        }

        public void StartLevel(int id, Transition t = Transition.Fade)
        {
            if (!Levels.Exists(id)) { Toast($"Level {id} isn't built yet"); return; }
            game.Load(id);
            Show(game, t);
        }

        // ------------------------------------------------------------ sheets & toasts

        /// Opens a sheet prefab (Prefabs/Sheets) on the overlay: scrim fades in, the panel rises on a spring (A7).
        public T OpenSheet<T>(T prefab) where T : SheetContent
        {
            var content = Instantiate(prefab, overlay);
            content.name = prefab.name;
            var sheet = content.Sheet;
            sheet.Attach(this, safe);
            sheets.Add(sheet);
            content.OnOpen(this);
            sheet.PlayEnter();
            Feedback.Play(Cue.SheetOpen, 0.7f);
            return content;
        }

        internal void CloseSheet(SheetView h, bool instant)
        {
            if (h == null || h.Closing) return;
            h.Closing = true;
            sheets.Remove(h);
            void Kill() { if (h) Destroy(h.gameObject); h.onClosed?.Invoke(); }
            if (instant) { Kill(); return; }
            Feedback.Play(Cue.SheetClose, 0.6f);
            h.PlayExit(Kill);
        }

        public void CloseAllSheets(bool instant) { foreach (var s in sheets.ToArray()) CloseSheet(s, instant); }
        public bool SheetOpen => sheets.Count > 0;

        ToastView toast;
        public void Toast(string text, string icon = null, float stay = 1.4f)
        {
            if (toast != null) { toast.transform.DOKill(); Destroy(toast.gameObject); }
            toast = Instantiate(prefabs.toast, toasts);
            toast.Show(text, icon != null ? Art.Get(icon) : null, stay);
            Feedback.Play(Cue.Toast, 0.6f);
        }

        // ------------------------------------------------------------ economy feedback

        /// Coin/diamond flies from its pill to the button, pill bumps, red "-N" floats up (A10/A11 spending).
        public void SpendFx(CurrencyPill pill, RectTransform target, int amount)
        {
            if (pill == null) return;
            Feedback.Play(Cue.Spend);
            var icon = UI.Icon(overlay, "Spend", pill.diamond ? "icon_diamond" : "icon_coin", 22);
            var irt = icon.rectTransform;
            irt.position = pill.IconPos;
            Vector3 from = irt.position, to = target != null ? target.position : from;
            DOTween.To(() => 0f, t =>
            {
                Vector3 mid = (from + to) / 2 + Vector3.up * 24f * canvas.scaleFactor;
                float u = 1 - t; irt.position = u * u * from + 2 * u * t * mid + t * t * to;
            }, 1f, 0.46f).SetEase(Ease.InOutCubic).OnComplete(() => { Destroy(icon.gameObject); if (target) Tw.Pop(target, 1.12f, 0.25f); });
            DOVirtual.DelayedCall(0.5f, () => pill.Bump());
            var minus = UI.Txt(overlay, "-" + amount, 15, Palette.WireRed, Fonts.Title);
            minus.rectTransform.position = pill.transform.position + new Vector3(0, -26f * canvas.scaleFactor, 0);
            var mrt = minus.rectTransform;
            DOTween.Sequence().Append(mrt.DOMoveY(mrt.position.y + 22 * canvas.scaleFactor, 0.8f).SetEase(Ease.OutCubic))
                .Join(Tw.Fade(minus, 0, 0.8f).SetEase(Ease.InQuad)).OnComplete(() => Destroy(minus.gameObject));
        }

        public float ScaleFactor => canvas.scaleFactor;
    }
}
