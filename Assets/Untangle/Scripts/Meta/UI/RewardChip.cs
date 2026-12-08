using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// Figma "Reward Chip": cream pill, 1.5px soft border, icon 18 + amount (Nunito ExtraBold 15).
    /// Sized by its HorizontalLayoutGroup + ContentSizeFitter.
    public class RewardChip : MonoBehaviour
    {
        public Image icon;
        public TMP_Text amount;
        public CanvasGroup group;

        public RectTransform rt => (RectTransform)transform;

        public void Set(Reward r) => Set(MetaArt.RewardIcon(r.type), MetaArt.Amount(r));

        public void Set(Sprite sprite, string text)
        {
            icon.sprite = sprite;
            amount.text = text;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        public float Alpha { get => group.alpha; set => group.alpha = value; }
    }
}
