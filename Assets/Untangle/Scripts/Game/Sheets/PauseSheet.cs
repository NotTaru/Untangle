using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Untangle.Game
{
    public class PauseSheet : SheetContent
    {
        public TMP_Text line;
        public RectTransform mochi;
        /// levelSelect is the "Home" button since the meta update (field name kept so the prefab reference stays).
        public PillButton resume, restart, levelSelect;
        public override void OnOpen(App a)
        {
            base.OnOpen(a);
            resume.Bind(Close);
            // A7: after the sheet lands Mochi tilts 6°, -4°, back to 0
            DG.Tweening.DOTween.Sequence().SetTarget(mochi).AppendInterval(0.85f)
                .Append(mochi.DOLocalRotate(new Vector3(0, 0, 6), 0.2f).SetEase(DG.Tweening.Ease.InOutSine))
                .Append(mochi.DOLocalRotate(new Vector3(0, 0, -4), 0.25f).SetEase(DG.Tweening.Ease.InOutSine))
                .Append(mochi.DOLocalRotate(Vector3.zero, 0.2f).SetEase(DG.Tweening.Ease.InOutSine));
        }
    }
}
