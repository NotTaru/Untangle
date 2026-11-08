using TMPro;
using UnityEngine;

namespace Untangle.Game
{
    public class NeedCoinsSheet : SheetContent
    {
        public RectTransform coin;
        public TMP_Text line, tip;
        public PillButton gotIt;
        public override void OnOpen(App a) { base.OnOpen(a); gotIt.Bind(Close); }
    }
}
