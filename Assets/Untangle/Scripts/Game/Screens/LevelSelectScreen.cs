using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using Untangle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// 03 · Level Select. Header, progress and legend live in Prefabs/Screens/Level Select.prefab;
    /// the 5-wide grid is filled from the Level Tile prefab, one per level.
    public class LevelSelectScreen : ScreenBase
    {
        [SerializeField] Button back;
        [SerializeField] TMP_Text countText;
        [SerializeField] RectTransform progressValue, progressYarn;
        [SerializeField] ScrollRect scroll;
        [SerializeField] RectTransform grid;
        [SerializeField] LevelTile tilePrefab;
        [SerializeField] float tileStep = 72f;

        readonly Dictionary<int, LevelTile> tiles = new Dictionary<int, LevelTile>();
        int pendingUnlockFrom = -1;
        Tween autoStart;

        public override void Init(App a)
        {
            base.Init(a);
            UI.Bind(back, () => app.Show(app.Home, Transition.PushRight));
            int rows = (Progression.LevelCount + 4) / 5;
            grid.sizeDelta = new Vector2(grid.sizeDelta.x, tileStep * rows + 80);
            for (int i = 1; i <= Progression.LevelCount; i++)
            {
                int id = i;
                var t = Instantiate(tilePrefab, grid);
                t.name = "Level " + id;
                t.rt.anchoredPosition = new Vector2(((id - 1) % 5) * tileStep + 27, -(((id - 1) / 5) * tileStep + 27));
                t.num.text = id.ToString();
                UI.Bind(t.button, () => TapTile(id));
                tiles[id] = t;
            }
        }

        enum TileState { Done, Current, Locked, Missing }

        TileState StateOf(int id)
        {
            if (!Levels.Exists(id)) return TileState.Missing;
            if (Save.IsDone(id)) return TileState.Done;
            return Levels.IsUnlocked(id) ? TileState.Current : TileState.Locked;
        }

        void Paint(int id, TileState s)
        {
            var t = tiles[id];
            var rt = t.rt;
            rt.DOKill(); rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
            t.bg.color = s == TileState.Done ? Palette.Mint : s == TileState.Current ? Palette.Pink : s == TileState.Locked ? Palette.Hex("EDE3DC") : Palette.Hex("F4ECE6");
            t.num.color = s == TileState.Done || s == TileState.Current ? Color.white : Palette.Hex("BFAFA3");
            t.num.enabled = s != TileState.Locked && s != TileState.Done;
            t.icon.enabled = s == TileState.Locked || s == TileState.Done;
            t.icon.sprite = Art.Get(s == TileState.Done ? "icon_check" : "icon_lock");
            t.icon.color = s == TileState.Done ? Color.white : Palette.Hex("A3877C");
            t.icon.rectTransform.sizeDelta = s == TileState.Done ? new Vector2(24, 24) : new Vector2(20, 20);
            if (s == TileState.Missing) t.num.color = new Color(0.75f, 0.69f, 0.64f, 0.6f);
            if (s == TileState.Current) rt.DOScale(1.06f, 0.7f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        void PaintAll() { foreach (var id in tiles.Keys) Paint(id, StateOf(id)); }

        void SetProgress(int done, bool animate)
        {
            countText.text = $"{done} / {Progression.LevelCount} untangled";
            float w = Mathf.Max(14f, 342f * done / Progression.LevelCount);
            if (animate)
            {
                Tw.Size(progressValue, new Vector2(w, 0), 0.6f).SetEase(Ease.InOutCubic);
                Tw.Anchor(progressYarn, new Vector2(w, 0), 0.6f).SetEase(Ease.InOutCubic);
                progressYarn.DOLocalRotate(new Vector3(0, 0, -360), 0.6f, RotateMode.FastBeyond360);
            }
            else { progressValue.sizeDelta = new Vector2(w, 0); progressYarn.anchoredPosition = new Vector2(w, 0); }
        }

        public void PlayUnlockAfterWin(int completedId) => pendingUnlockFrom = completedId;

        public override void OnShow()
        {
            autoStart?.Kill();
            int done = Save.Data.completed.Count;
            if (pendingUnlockFrom < 0) { PaintAll(); SetProgress(done, false); ScrollTo(Levels.Current); return; }

            // A16 unlock sequence: progress grows, cleared tile -> Done, next tile drops its lock -> Current, then auto-start after 2.5s
            int from = pendingUnlockFrom; pendingUnlockFrom = -1;
            int next = Levels.NextAfter(from);
            PaintAll();
            Paint(from, TileState.Current);
            if (next > 0) Paint(next, TileState.Locked);
            SetProgress(done - 1, false);
            ScrollTo(next > 0 ? next : from);
            var seq = DOTween.Sequence().SetTarget(this);
            seq.AppendInterval(0.4f);
            seq.AppendCallback(() => SetProgress(done, true));
            seq.AppendInterval(0.6f);
            seq.AppendCallback(() => { Paint(from, TileState.Done); Tw.Pop(tiles[from].rt, 1.15f, 0.4f); });
            if (next > 0)
            {
                seq.AppendInterval(0.4f);
                var rt = tiles[next].rt;
                seq.Append(rt.DOLocalRotate(new Vector3(0, 0, 7), 0.07f)).Append(rt.DOLocalRotate(new Vector3(0, 0, -7), 0.14f)).Append(rt.DOLocalRotate(Vector3.zero, 0.07f));
                seq.AppendCallback(() =>
                {
                    var lockIcon = UI.Icon(root, "Falling lock", "icon_lock", 20);
                    lockIcon.rectTransform.position = rt.position;
                    var lrt = lockIcon.rectTransform;
                    DOTween.Sequence().Append(lrt.DOMoveY(lrt.position.y + 20 * app.ScaleFactor, 0.15f).SetEase(Ease.OutQuad))
                        .Append(lrt.DOMoveY(lrt.position.y - 120 * app.ScaleFactor, 0.5f).SetEase(Ease.InQuad))
                        .Join(lrt.DOLocalRotate(new Vector3(0, 0, 90), 0.5f)).Join(Tw.Fade(lockIcon, 0, 0.5f))
                        .OnComplete(() => Destroy(lrt.gameObject));
                    Feedback.Play("unlock");
                    Paint(next, TileState.Current);
                    rt.DOKill(); rt.localScale = Vector3.one * 0.7f;
                    rt.DOScale(1f, 0.35f).SetEase(Ease.OutBack).OnComplete(() => Paint(next, TileState.Current));
                });
                autoStart = DOVirtual.DelayedCall(2.5f + 1.9f, () => { if (gameObject.activeInHierarchy) app.StartLevel(next); });
            }
            else seq.AppendCallback(() => app.Toast("More levels coming soon!"));
        }

        public override void OnHide() { autoStart?.Kill(); DOTween.Kill(this); foreach (var t in tiles.Values) t.rt.DOKill(); }

        public override bool OnBack() { app.Show(app.Home, Transition.PushRight); return true; }

        void ScrollTo(int id)
        {
            int row = (id - 1) / 5;
            float y = Mathf.Max(0, row * tileStep - 144);
            scroll.content.anchoredPosition = new Vector2(0, y - 12);
        }

        void TapTile(int id)
        {
            autoStart?.Kill();
            var s = StateOf(id);
            var rt = tiles[id].rt;
            if (s == TileState.Done || s == TileState.Current) { app.StartLevel(id); return; }
            // A17: shake ±6px and tilt ±5°, toast
            DOTween.Sequence().Append(Tw.Shake(rt, 6, 3, 0.3f)).Join(rt.DOPunchRotation(new Vector3(0, 0, 5), 0.3f, 8));
            Feedback.Haptic("error");
            app.Toast(s == TileState.Missing ? $"Level {id} isn't in this build yet" : $"Complete level {Levels.Current} first");
        }
    }
}
