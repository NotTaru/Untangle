using TMPro;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// Figma "Price Pill" (38px, r16, min width 76). Money = real money, Coin / Diamond = soft currency, Free = rewarded ad,
    /// Claim / Claimed / Locked for quests, login and achievements, Wait = free video on cooldown (clock + "2:41").
    /// Pressing scales it to 0.9 (PressScale).
    public class PricePill : MonoBehaviour
    {
        public enum Kind { Money, Coin, Diamond, Free, Claim, Claimed, Locked, Wait }

        public Button button;
        public Image shadow, fill, icon;
        public TMP_Text label;

        public Kind kind { get; private set; }
        public RectTransform rt => (RectTransform)transform;

        public void Set(Kind k, string text = null)
        {
            kind = k;
            bool pink = k == Kind.Money || k == Kind.Coin || k == Kind.Diamond;
            bool mint = k == Kind.Free || k == Kind.Claim;
            bool grey = k == Kind.Claimed || k == Kind.Locked || k == Kind.Wait;
            fill.color = pink ? Palette.Pink : mint ? Palette.Mint : Palette.Locked;
            shadow.gameObject.SetActive(pink || k == Kind.Claim);
            shadow.color = pink ? Palette.PinkShadow : Palette.MintShadow;
            icon.gameObject.SetActive(k == Kind.Coin || k == Kind.Diamond || grey);
            icon.sprite = Art.Get(k == Kind.Coin ? "icon_coin" : k == Kind.Diamond ? "icon_diamond" : k == Kind.Claimed ? "icon_check" : k == Kind.Wait ? "icon_clock" : "icon_lock");
            icon.color = new Color(1, 1, 1, grey ? 0.6f : 1f);
            label.color = grey ? Palette.TextSoft : Color.white;
            label.text = text ?? (k == Kind.Free ? "Free" : k == Kind.Claim ? "Claim" : k == Kind.Claimed ? "Claimed" : k == Kind.Locked ? "Locked" : label.text);
            label.gameObject.SetActive(true);
            SetIconSize(IconSize);
            button.interactable = !grey;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        const float IconSize = 18f;

        /// Icon instead of the label, after Set(). 17b: the Free pill shows the white ad icon (24px).
        public void IconOnly(string sprite, float size = 24f)
        {
            icon.gameObject.SetActive(true);
            icon.sprite = Art.Get(sprite);
            icon.color = Color.white;
            label.gameObject.SetActive(false);
            SetIconSize(size);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        void SetIconSize(float size)
        {
            var le = icon.GetComponent<LayoutElement>();
            if (le != null) { le.preferredWidth = size; le.preferredHeight = size; }
            icon.rectTransform.sizeDelta = new Vector2(size, size);
        }
    }
}
