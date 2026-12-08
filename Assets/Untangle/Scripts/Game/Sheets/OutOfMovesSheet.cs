using TMPro;
using UnityEngine;

namespace Untangle.Game
{
    /// 07 / A4 · Out of Moves: 361 tall (80 top, 44 bottom, 12 gap), Undo (Mint, coin chip) + Retry (Primary).
    public class OutOfMovesSheet : SheetContent
    {
        public RectTransform mochi;
        public TMP_Text line;
        public PillButton undo, retry;
        public TMP_Text undoCost;
    }
}
