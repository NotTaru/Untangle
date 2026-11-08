using TMPro;
using UnityEngine;

namespace Untangle.Game
{
    public class PauseSheet : SheetContent
    {
        public TMP_Text line;
        public RectTransform mochi;
        public PillButton resume, restart, levelSelect;
        public override void OnOpen(App a) { base.OnOpen(a); resume.Bind(Close); }
    }
}
