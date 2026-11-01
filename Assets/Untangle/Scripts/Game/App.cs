using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Untangle.Game
{
    public enum Transition { None, Fade, SlideFromRight, PushLeft, PushRight, Dissolve }

    public abstract class ScreenBase
    {
        public RectTransform root;
        public CanvasGroup group;
        protected App app;
        public virtual void Init(App a, RectTransform r) { app = a; root = r; group = UI.Group(r.gameObject); }
        public virtual void OnShow() { }
        public virtual void OnHide() { }
        public virtual bool OnBack() => false;   // Android back button; return true when handled
    }

    /// Root of the game: builds camera/canvas/event system, owns screens, sheets, toasts and currency pills.
    public class App : MonoBehaviour
    {
        public static App I { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => I = null;
        void OnDestroy() { if (I == this) I = null; DOTween.KillAll(); }

        public RectTransform Column { get; private set; }   // 390-wide, safe-area column
        public RectTransform Overlay { get; private set; }  // sheets / popups
        public RectTransform Toasts { get; private set; }
        Canvas canvas; CanvasScaler scaler;
        RectTransform safe;
        ScreenBase current;
        readonly List<SheetHandle> sheets = new List<SheetHandle>();
        Rect lastSafe; Vector2Int lastSize;

        public HomeScreen Home; public LevelSelectScreen LevelSelect; public HowToPlayScreen HowTo; public GameScreen Game;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null || FindAnyObjectByType<App>() != null) return;
            if (SceneManager.GetActiveScene().name != "Main") return;   // only auto-start in the game scene
            new GameObject("Untangle App").AddComponent<App>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = 60;
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly).SetCapacity(500, 100);
            Feedback.Init(gameObject);
            BuildRoot();

            Home = Make<HomeScreen>("Home");
            LevelSelect = Make<LevelSelectScreen>("Level Select");
            HowTo = Make<HowToPlayScreen>("How To Play");
            Game = Make<GameScreen>("Gameplay");
            Show(Home, Transition.None);

            // "Play test" from the Level Editor jumps straight into a level
            int test = PlayerPrefs.GetInt("untangle.testLevel", 0);
            if (test > 0) { PlayerPrefs.DeleteKey("untangle.testLevel"); PlayerPrefs.Save(); if (Levels.Exists(test)) StartLevel(test, Transition.None); }
        }

        T Make<T>(string name) where T : ScreenBase, new()
        {
            var r = UI.Stretch(UI.Rect(Column, name));
            var s = new T();
            s.Init(this, r);
            r.gameObject.SetActive(false);
            return s;
        }

        void BuildRoot()
        {
            var cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; cam.orthographic = true; }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Cream;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                var module = es.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
                DontDestroyOnLoad(es);
            }

            var cgo = new GameObject("Canvas", typeof(RectTransform));
            cgo.layer = 5;
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cgo.AddComponent<GraphicRaycaster>();

            var bg = UI.Img(cgo.transform, "Background", Art.Get("ui_round"), Palette.Cream);
            bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 100;
            UI.Stretch(bg.rectTransform, -50, -50, -50, -50);

            safe = UI.Stretch(UI.Rect(cgo.transform, "SafeArea"));
            Column = UI.Rect(safe, "Column");
            Column.anchorMin = new Vector2(0.5f, 0); Column.anchorMax = new Vector2(0.5f, 1);
            Column.sizeDelta = new Vector2(390, 0);
            Overlay = UI.Stretch(UI.Rect(cgo.transform, "Overlay"));
            Toasts = UI.Stretch(UI.Rect(safe, "Toasts"));
            Toasts.SetAsLastSibling();
            ApplySafeArea();
        }

        void Update()
        {
            if (Screen.safeArea != lastSafe || lastSize.x != Screen.width || lastSize.y != Screen.height) ApplySafeArea();
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) Back();
            if (current == Game) Game.Tick(Time.unscaledDeltaTime);
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea; lastSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            // narrow phones match width (390 wide column), wide screens match height
            scaler.matchWidthOrHeight = (Screen.width / (float)Screen.height) > 390f / 844f ? 1f : 0f;
            var sa = Screen.safeArea;
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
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
            next.root.gameObject.SetActive(true);
            next.root.SetAsLastSibling();
            next.group.alpha = 1; next.root.anchoredPosition = Vector2.zero;
            next.group.blocksRaycasts = false;
            next.OnShow();
            float d = t == Transition.Fade ? 0.5f : t == Transition.Dissolve ? 0.4f : 0.4f;
            void Done() { next.group.blocksRaycasts = true; if (prev != null && prev != next) { prev.OnHide(); prev.root.gameObject.SetActive(false); prev.root.anchoredPosition = Vector2.zero; prev.group.alpha = 1; } }
            if (t == Transition.None || prev == null || prev == next) { Done(); return; }
            prev.group.blocksRaycasts = false;
            switch (t)
            {
                case Transition.Fade:
                case Transition.Dissolve:
                    next.group.alpha = 0;
                    Tw.Fade(next.group, 1, d).SetEase(Ease.OutCubic).OnComplete(Done);
                    break;
                case Transition.SlideFromRight:
                    next.root.anchoredPosition = new Vector2(420, 0);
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
            Game.Load(id);
            Show(Game, t);
        }

        // ------------------------------------------------------------ sheets & toasts

        public class SheetHandle
        {
            public RectTransform root, panel;
            public Image scrim;
            public bool bottom;
            public Action onClosed;
            /// When set, the X button, a tap on the scrim and the Back key run this instead of just closing.
            public Action onDismiss;
            internal App app;
            bool closing;
            public void Close() => app.CloseSheet(this, false);
            public void Dismiss() { if (closing) return; if (onDismiss != null) onDismiss(); else Close(); }
            internal bool Closing { get => closing; set => closing = value; }
        }

        /// Bottom sheet (Pause, Out of moves, Top-up...). Content is built by the caller into panel. Height in Figma units.
        public SheetHandle Sheet(float height, Action<SheetHandle> build, bool closeOnScrim = true, bool bottom = true, float width = 390)
        {
            var h = new SheetHandle { app = this, bottom = bottom };
            h.root = UI.Stretch(UI.Rect(Overlay, "Sheet"));
            h.scrim = UI.Scrim(h.root, closeOnScrim ? () => h.Dismiss() : (Action)(() => { }));
            var holder = UI.Stretch(UI.Rect(h.root, "SafeHolder"));
            holder.anchorMin = safe.anchorMin; holder.anchorMax = safe.anchorMax; holder.offsetMin = holder.offsetMax = Vector2.zero;
            var panelImg = UI.Round(holder, "Panel", Color.white, 32, true);
            h.panel = panelImg.rectTransform;
            if (bottom)
            {
                h.panel.anchorMin = h.panel.anchorMax = new Vector2(0.5f, 0); h.panel.pivot = new Vector2(0.5f, 0);
                h.panel.sizeDelta = new Vector2(Mathf.Max(width, 390) + 4, height + 60);
                h.panel.anchoredPosition = new Vector2(0, -60);
            }
            else
            {
                h.panel.anchorMin = h.panel.anchorMax = new Vector2(0.5f, 0.5f);
                h.panel.sizeDelta = new Vector2(width, height);
            }
            build(h);
            sheets.Add(h);
            // enter: scrim fades, sheet rises on a spring (A7)
            h.scrim.color = new Color(Palette.Scrim.r, Palette.Scrim.g, Palette.Scrim.b, 0);
            Tw.Fade(h.scrim, Palette.Scrim.a, 0.25f);
            if (bottom)
            {
                var to = h.panel.anchoredPosition;
                h.panel.anchoredPosition = to + new Vector2(0, -(height + 120));
                Tw.Anchor(h.panel, to, 0.35f).SetEase(Ease.OutBack, 0.9f);
            }
            else
            {
                h.panel.localScale = Vector3.one * 0.9f;
                var g = UI.Group(h.panel.gameObject); g.alpha = 0;
                h.panel.DOScale(1f, 0.32f).SetEase(Ease.OutBack); Tw.Fade(g, 1, 0.2f);
            }
            return h;
        }

        internal void CloseSheet(SheetHandle h, bool instant)
        {
            if (h == null || h.Closing) return;
            h.Closing = true;
            sheets.Remove(h);
            void Kill() { if (h.root) Destroy(h.root.gameObject); h.onClosed?.Invoke(); }
            if (instant) { Kill(); return; }
            // exits are the entrance reversed, ~70% duration, ease-in
            Tw.Fade(h.scrim, 0f, 0.25f);
            if (h.bottom) Tw.Anchor(h.panel, h.panel.anchoredPosition + new Vector2(0, -(h.panel.sizeDelta.y + 60)), 0.27f).SetEase(Ease.InCubic).OnComplete(Kill);
            else { h.panel.DOScale(0.92f, 0.24f).SetEase(Ease.InCubic); Tw.Fade(UI.Group(h.panel.gameObject), 0f, 0.24f).OnComplete(Kill); }
        }

        public void CloseAllSheets(bool instant) { foreach (var s in sheets.ToArray()) CloseSheet(s, instant); }
        public bool SheetOpen => sheets.Count > 0;

        RectTransform toast;
        public void Toast(string text, string icon = null, float stay = 1.4f)
        {
            if (toast != null) { toast.DOKill(); Destroy(toast.gameObject); }
            var bg = UI.Round(Toasts, "Toast", Palette.Text, 17);
            toast = bg.rectTransform;
            toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 0); toast.pivot = new Vector2(0.5f, 0.5f);
            var t = UI.Txt(toast, text, 14, Color.white, Fonts.Heavy);
            float w = t.preferredWidth + 28 + (icon != null ? 22 : 0);
            toast.sizeDelta = new Vector2(w, 34);
            t.rectTransform.anchoredPosition = new Vector2(icon != null ? -10 : 0, 0);
            t.rectTransform.sizeDelta = new Vector2(t.preferredWidth + 4, 30);
            if (icon != null) { var ic = UI.Icon(toast, "Icon", icon, 18); ic.rectTransform.anchoredPosition = new Vector2(w / 2 - 22, 0); }
            toast.anchoredPosition = new Vector2(0, 190);
            toast.localScale = Vector3.one * 0.7f;
            var tt = toast;
            var g = UI.Group(tt.gameObject);
            DOTween.Sequence().SetTarget(tt)
                .Append(tt.DOScale(1f, 0.3f).SetEase(Ease.OutBack))
                .AppendInterval(stay)
                .Append(Tw.Fade(g, 0, 0.25f))
                .OnComplete(() => { if (tt) Destroy(tt.gameObject); });
        }

        // ------------------------------------------------------------ economy feedback

        /// Coin/diamond flies from its pill to the button, pill bumps, red "-N" floats up (A10/A11 spending).
        public void SpendFx(CurrencyPill pill, RectTransform target, int amount)
        {
            if (pill == null) return;
            var icon = UI.Icon(Overlay, "Spend", pill.diamond ? "icon_diamond" : "icon_coin", 22);
            var irt = icon.rectTransform;
            irt.position = pill.IconPos;
            Vector3 from = irt.position, to = target != null ? target.position : from;
            DOTween.To(() => 0f, t =>
            {
                Vector3 mid = (from + to) / 2 + Vector3.up * 24f * canvas.scaleFactor;
                float u = 1 - t; irt.position = u * u * from + 2 * u * t * mid + t * t * to;
            }, 1f, 0.46f).SetEase(Ease.InOutCubic).OnComplete(() => { Destroy(icon.gameObject); if (target) Tw.Pop(target, 1.12f, 0.25f); });
            DOVirtual.DelayedCall(0.5f, () => pill.Bump());
            var minus = UI.Txt(Overlay, "-" + amount, 15, Palette.WireRed, Fonts.Title);
            minus.rectTransform.position = pill.transform.position + new Vector3(0, -26f * canvas.scaleFactor, 0);
            var mrt = minus.rectTransform;
            DOTween.Sequence().Append(mrt.DOMoveY(mrt.position.y + 22 * canvas.scaleFactor, 0.8f).SetEase(Ease.OutCubic))
                .Join(Tw.Fade(minus, 0, 0.8f).SetEase(Ease.InQuad)).OnComplete(() => Destroy(minus.gameObject));
        }

        public float ScaleFactor => canvas.scaleFactor;
    }

    /// Coin Pill (no +) and Diamond Pill (with + that opens Get diamonds).
    public class CurrencyPill : MonoBehaviour
    {
        public bool diamond;
        Text label;
        RectTransform iconRt;
        int shown = -1;

        public Vector3 IconPos => iconRt.position;

        public static CurrencyPill Create(Transform parent, bool diamond, float x, float y)
        {
            float w = diamond ? 98 : 86;
            var bg = UI.Round(parent, diamond ? "Diamond Pill" : "Coin Pill", Color.white, 20, true);
            UI.Top(bg.rectTransform, x, y, w, 40);
            var border = UI.Round(bg.transform, "Edge", Palette.Border, 20); UI.Stretch(border.rectTransform, 0, 0, 0, -2); border.transform.SetAsFirstSibling();
            var p = bg.gameObject.AddComponent<CurrencyPill>();
            p.diamond = diamond;
            var icon = UI.Icon(bg.transform, "Icon", diamond ? "icon_diamond" : "icon_coin", 22);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(20, 0);
            p.iconRt = icon.rectTransform;
            p.label = UI.Txt(bg.transform, "0", 16, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft);
            p.label.rectTransform.anchorMin = new Vector2(0, 0); p.label.rectTransform.anchorMax = new Vector2(1, 1);
            p.label.rectTransform.offsetMin = new Vector2(36, 0); p.label.rectTransform.offsetMax = new Vector2(diamond ? -30 : -8, 0);
            if (diamond)
            {
                var plus = UI.Circle(bg.transform, "Plus", Palette.Pink, 24, true);
                plus.rectTransform.anchorMin = plus.rectTransform.anchorMax = new Vector2(1, 0.5f);
                plus.rectTransform.anchoredPosition = new Vector2(-18, 0);
                var pi = UI.Icon(plus.transform, "Icon", "icon_plus", 16); pi.color = Color.white;
                UI.Button(plus, () => Shop.OpenDiamonds(null));
            }
            p.Refresh(false);
            Save.Changed += p.OnChanged;
            return p;
        }

        void OnDestroy() => Save.Changed -= OnChanged;
        void OnChanged() => Refresh(false);

        public void Refresh(bool animate)
        {
            int v = diamond ? Save.Data.diamonds : Save.Data.coins;
            if (v == shown) return;
            label.text = v.ToString("#,0");
            shown = v;
        }

        public void Bump() { Refresh(false); Tw.Pop(transform, 1.12f, 0.3f); }
    }
}
