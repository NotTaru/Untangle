using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// One ball in the Level Select grid.
    public class LevelTile : MonoBehaviour
    {
        public Image bg;
        public TMP_Text num;
        public Image icon;
        public Button button;
        public RectTransform rt => (RectTransform)transform;
    }
}
