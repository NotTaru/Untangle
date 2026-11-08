using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Dark pill toast above the toolbar; sizes itself to the text.
    public class ToastView : MonoBehaviour
    {
        [SerializeField] TMP_Text text;
        [SerializeField] Image icon;
        [SerializeField] CanvasGroup group;

        public void Show(string message, Sprite iconSprite, float stay)
        {
            var rt = (RectTransform)transform;
            text.text = message;
            bool hasIcon = iconSprite != null;
            icon.gameObject.SetActive(hasIcon);
            if (hasIcon) icon.sprite = iconSprite;
            float tw = text.GetPreferredValues(message).x;
            float w = tw + 28 + (hasIcon ? 22 : 0);
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            text.rectTransform.anchoredPosition = new Vector2(hasIcon ? -10 : 0, 0);
            text.rectTransform.sizeDelta = new Vector2(tw + 4, text.rectTransform.sizeDelta.y);
            if (hasIcon) icon.rectTransform.anchoredPosition = new Vector2(w / 2 - 22, 0);
            rt.localScale = Vector3.one * 0.7f;
            group.alpha = 1;
            DOTween.Sequence().SetTarget(transform)
                .Append(rt.DOScale(1f, 0.3f).SetEase(Ease.OutBack))
                .AppendInterval(stay)
                .Append(Tw.Fade(group, 0, 0.25f))
                .OnComplete(() => { if (this) Destroy(gameObject); });
        }
    }
}
