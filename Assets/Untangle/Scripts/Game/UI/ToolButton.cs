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
        [SerializeField] Image circle, icon, badge, badgeIcon;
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
            circle.color = s == State.Active ? Palette.Hex("FFE3E8") : Color.white;
            icon.color = new Color(1, 1, 1, s == State.Unaffordable || s == State.Disabled ? 0.4f : 1f);
            bool poor = s == State.Unaffordable;
            badge.color = poor ? Palette.Hex("E6DCD5") : s == State.Active ? Palette.WireRed : (diamond ? Palette.Diamond : Palette.Coin);
            badgeIcon.sprite = Art.Get(poor ? "icon_lock" : diamond ? "icon_diamond" : "icon_coin");
            price.color = s == State.Active ? Color.white : Palette.Text;
            label.color = new Color(Palette.TextSoft.r, Palette.TextSoft.g, Palette.TextSoft.b, poor || s == State.Disabled ? 0.5f : 1f);
            group.alpha = s == State.Disabled ? 0.5f : 1f;
        }

        public void Shake() { Tw.Shake(rt, 6, 3, 0.3f); Feedback.Haptic("error"); }
    }
}
