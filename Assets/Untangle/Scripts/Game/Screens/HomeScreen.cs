using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// 01 · Home. Layout in Prefabs/Screens/Home.prefab.
    public class HomeScreen : ScreenBase
    {
        [SerializeField] Button settings;
        [SerializeField] PillButton play, howTo, levels;
        [SerializeField] RectTransform mochi;

        public override void Init(App a)
        {
            base.Init(a);
            UI.Bind(settings, OpenSettings);
            play.Bind(() => app.StartLevel(Levels.Current));
            howTo.Bind(() => app.Show(app.HowTo, Transition.SlideFromRight));
            levels.Bind(() => app.Show(app.LevelSelect, Transition.PushLeft));
        }

        public override void OnShow()
        {
            int cur = Levels.Current;
            play.Text = Levels.All.TrueForAll(l => Save.IsDone(l.id)) ? "Play again" : $"Play · Level {cur}";
            // A1 idle loop: Mochi sways, play button breathes
            mochi.DOKill(); play.transform.DOKill();
            mochi.localRotation = Quaternion.Euler(0, 0, -4);
            mochi.DOLocalRotate(new Vector3(0, 0, 4), 1.4f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
            play.transform.localScale = Vector3.one;
            play.transform.DOScale(1.03f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        public override void OnHide() { mochi.DOKill(); play.transform.DOKill(); play.transform.localScale = Vector3.one; }

        void OpenSettings() => app.OpenSheet(app.Prefabs.settings);
    }
}
