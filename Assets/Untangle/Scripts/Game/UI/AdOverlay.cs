using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// The fake full-screen ad PlaceholderAdProvider shows in the Editor (real ads on devices: LevelPlayAdProvider).
    public class AdOverlay : MonoBehaviour
    {
        public CanvasGroup group;
        public TMP_Text countdown;
        public Button close;
    }
}
