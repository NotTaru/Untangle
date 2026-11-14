using TMPro;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// Figma "Day Tile" (7-day login, 96 tall, r18). Claimed = mint with check; Today = pink border + drop (tap to claim);
    /// Upcoming = cream. The day-7 tile (two rewards) is the gift: gold border on cream-yellow while upcoming.
    public class DayTile : MonoBehaviour
    {
        public Button button;
        public RectTransform body;
        public Image shadow, border, fill, icon;
        public TMP_Text day, amount;
        public GameObject check;

        public DayStatus status { get; private set; }

        public void Set(int dayNumber, LoginRow row, DayStatus s)
        {
            status = s;
            bool gift = row != null && row.HasSecond;
            day.text = "DAY " + dayNumber;
            icon.sprite = gift ? Art.Get("icon_gift") : row != null ? MetaArt.RewardIcon(row.rewardType) : Art.Get("icon_coin");
            amount.text = gift ? "Big gift" : row != null ? MetaArt.Amount(row.Reward) : "";

            bool claimed = s == DayStatus.Claimed, today = s == DayStatus.Today;
            fill.color = claimed ? MetaColors.MintTile : today ? Color.white : gift ? Palette.WarningBg : Palette.Cream;
            border.color = claimed ? MetaColors.MintTileLine : today ? Palette.Pink : gift ? MetaColors.Gold : Palette.Border;
            SetBorderWidth(today || (gift && !claimed) ? 2.5f : 2f);
            shadow.gameObject.SetActive(today);
            shadow.color = Palette.PinkShadow;
            day.color = today ? Palette.PinkShadow : Palette.TextSoft;
            icon.color = new Color(1, 1, 1, claimed ? 0.5f : 1f);
            amount.color = new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, claimed ? 0.5f : 1f);
            check.SetActive(claimed);
            button.interactable = today;
        }

        void SetBorderWidth(float w)
        {
            var f = fill.rectTransform;
            f.offsetMin = new Vector2(w, w); f.offsetMax = new Vector2(-w, -w);
        }
    }
}
