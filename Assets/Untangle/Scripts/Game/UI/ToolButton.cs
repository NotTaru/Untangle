using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Toolbar tool (Undo / Hint / Eraser): white circle, price badge, label.
    public class ToolButton : MonoBehaviour
    {
        public enum State { Default, Active, Unaffordable, Disabled }
        public bool diamond;
        [SerializeField] Button button;
        [SerializeField] Image square, squareBorder, squareShadow, icon, badge, badgeBorder, badgeIcon;
        [SerializeField] TMP_Text price, label;
        [SerializeField] CanvasGroup group;
        public State state;
        public int cost { get; private set; }

        public RectTransform rt => (RectTransform)transform;

        public void Init(int cost, Action onClick)
        {
            this.cost = cost;
            price.text = cost.ToString();
            UI.Bind(button, onClick);
        }

        public void Set(State s)
        {
            state = s;
            // Figma Tool Button: Default / Active (pink, red border, red glow) / Unaffordable (icon 40%, grey badge with lock)
            bool active = s == State.Active, poor = s == State.Unaffordable;
            square.color = active ? Palette.PinkBg : Color.white;
            squareBorder.color = active ? Palette.WireRed : Palette.Border;
            squareShadow.color = active ? new Color(Palette.WireRed.r, Palette.WireRed.g, Palette.WireRed.b, 0.35f) : Palette.Shadow;
            icon.color = new Color(1, 1, 1, poor || s == State.Disabled ? 0.4f : 1f);
            badge.color = poor ? Palette.Locked : diamond ? Palette.DiamondLight : Palette.Coin;
            badgeBorder.color = !poor && diamond ? Palette.Diamond : Color.white;
            badgeIcon.sprite = Art.Get(poor ? "icon_lock" : diamond ? "icon_diamond" : "icon_coin");
            price.color = poor ? Palette.TextSoft : Palette.Text;
            label.color = new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, poor || s == State.Disabled ? 0.5f : 1f);
            group.alpha = s == State.Disabled ? 0.5f : 1f;
        }

        public void Shake() { Tw.Shake(rt, 6, 3, 0.3f); Feedback.Haptic("error"); }
    }
}
