using TMPro;
using UnityEngine;

namespace Untangle.Game
{
    /// "New mechanic" popup. Each pane holds one illustration per mechanic key (child named after the key); only the matching one is shown.
    public class MechanicIntroSheet : SheetContent
    {
        public TMP_Text tagLabel, title, body, leftLabel, rightLabel;
        public RectTransform leftPane, rightPane;
        public PillButton gotIt;

        public override void OnOpen(App a) { base.OnOpen(a); gotIt.Bind(Close); }

        public void Fill(string key, string t, string b, string l, string r)
        {
            tagLabel.text = key == MechanicIntro.BlockedRule ? "RULE" : "NEW";
            title.text = t; body.text = b; leftLabel.text = l; rightLabel.text = r;
            foreach (Transform c in leftPane) if (c.name != "Bg") c.gameObject.SetActive(c.name == key);
            foreach (Transform c in rightPane) if (c.name != "Bg") c.gameObject.SetActive(c.name == key);
        }
    }
}
