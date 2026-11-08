using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// 02 · How to play. The demo board (A15) is a MiniBoard in the prefab; the loop below animates it.
    public class HowToPlayScreen : ScreenBase
    {
        [SerializeField] Button back;
        [SerializeField] PillButton go;
        [SerializeField] MiniBoard demo;
        [SerializeField] Image marker1, target, finger;
        Sequence loop;
        WireView ab, cd;

        public override void Init(App a)
        {
            base.Init(a);
            UI.Bind(back, () => app.Show(app.Home, Transition.PushRight));
            go.Bind(() => app.StartLevel(Levels.Current, Transition.PushLeft));
            ab = demo.Wire("A", "B"); cd = demo.Wire("C", "D");
        }

        void ResetDemo()
        {
            var b = demo.Yarn("B"); b.DOKill(); b.anchoredPosition = new Vector2(262, -202); b.localScale = Vector3.one;
            foreach (var y in demo.yarns) { y.rt.GetComponent<Image>().sprite = Art.Yarn("Grumpy", y.color); y.rt.localScale = Vector3.one; }
            ab.SetStyle(WireStyle.Crossing, false); cd.SetStyle(WireStyle.Crossing, false);
            marker1.enabled = true; marker1.rectTransform.localScale = Vector3.one;
            finger.color = new Color(1, 1, 1, 0); finger.rectTransform.anchoredPosition = new Vector2(280, -224);
            target.enabled = true;
            demo.Sync();
        }

        /// A15: loops every 4s - finger presses, drags B to the empty spot, crossing clears, everyone hops.
        public override void OnShow()
        {
            loop?.Kill();
            ResetDemo();
            var b = demo.Yarn("B");
            var f = finger.rectTransform;
            var demoGroup = UI.Group(demo.gameObject);
            loop = DOTween.Sequence().SetTarget(this);
            loop.Append(Tw.Fade(finger, 1, 0.3f));
            loop.Append(b.DOScale(1.08f, 0.12f)).Join(f.DOScale(0.85f, 0.12f));
            loop.AppendCallback(() => { ab.SetStyle(WireStyle.Preview, false); cd.SetStyle(WireStyle.Preview, false); marker1.enabled = false; });
            loop.Append(Tw.Anchor(b, new Vector2(171, -72), 0.9f).SetEase(Ease.InOutCubic).OnUpdate(demo.Sync))
                .Join(Tw.Anchor(f, new Vector2(189, -94), 0.9f).SetEase(Ease.InOutCubic));
            loop.AppendCallback(() =>
            {
                target.enabled = false;
                ab.SetStyle(WireStyle.Normal); cd.SetStyle(WireStyle.Normal);
                int k = 0;
                foreach (var ball in demo.yarns)
                {
                    var y = ball.rt; var color = ball.color; float delay = k++ * 0.08f;
                    DOTween.Sequence().SetDelay(delay).Append(Tw.SquashPop(y, () => y.GetComponent<Image>().sprite = Art.Yarn("Default", color)));
                }
            });
            loop.Append(b.DOScale(new Vector3(1.12f, 0.86f, 1), 0.08f)).Append(b.DOScale(1f, 0.25f).SetEase(Ease.OutBack)).Join(f.DOScale(1f, 0.2f)).Join(Tw.Fade(finger, 0, 0.3f));
            loop.AppendInterval(1.4f);
            loop.Append(Tw.Fade(demoGroup, 0.2f, 0.25f));
            loop.AppendCallback(ResetDemo);
            loop.Append(Tw.Fade(demoGroup, 1f, 0.25f));
            loop.SetLoops(-1);
        }

        public override void OnHide() { loop?.Kill(); UI.Group(demo.gameObject).alpha = 1; }
        public override bool OnBack() { app.Show(app.Home, Transition.PushRight); return true; }
    }
}
