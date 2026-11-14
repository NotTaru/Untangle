using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// Figma "Rail Button": 58px round badge (2px soft border, 4px drop), icon 32, label under it,
    /// red count dot on the top-right when something is ready.
    public class RailButton : MonoBehaviour
    {
        public Button button;
        public RectTransform disc;      // the round badge (wiggles in A29)
        public Image icon;
        public RectTransform dot;       // red count dot (pops in A29)
        public TMP_Text dotText;
        public TMP_Text label;
        [Tooltip("Whatever slides in from the left in A29 (the whole button).")]
        public CanvasGroup group;

        public RectTransform rt => (RectTransform)transform;
        public int Count { get; private set; }

        public void SetCount(int n)
        {
            Count = Mathf.Max(0, n);
            dot.gameObject.SetActive(Count > 0);
            if (Count == 0) return;
            dotText.text = Count > 9 ? "9+" : Count.ToString();
            dot.sizeDelta = new Vector2(Mathf.Max(22f, dotText.GetPreferredValues(dotText.text).x + 12f), 22f);
        }
    }
}
