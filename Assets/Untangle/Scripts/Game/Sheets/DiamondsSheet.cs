using TMPro;
using UnityEngine;

namespace Untangle.Game
{
    /// "Get diamonds" / "Need more diamonds". Pack cards are made from the hidden Pack template, one per Economy.DiamondPacks.
    public class DiamondsSheet : SheetContent
    {
        public RectTransform gem;
        public TMP_Text title, line;
        public DiamondPackRow packTemplate;
        public float firstPackY = 176f, packStep = 72f;
    }
}
