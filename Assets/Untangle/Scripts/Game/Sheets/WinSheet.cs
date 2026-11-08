using TMPro;
using UnityEngine;

namespace Untangle.Game
{
    public class WinSheet : SheetContent
    {
        public RectTransform mochi;
        public TMP_Text subtitle;
        public GameObject reward;
        public RectTransform rewardCoin;
        public TMP_Text rewardAmount;
        public TMP_Text movesValue, hintsValue;
        public PillButton next, replay;
        public RectTransform confettiRoot;
    }
}
