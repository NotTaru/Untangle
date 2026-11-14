using TMPro;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// Figma "Goal Card": a quest or achievement row (342 wide, r20, padding 12).
    /// InProgress = soft border; Claimable = mint border + drop + Claim pill; Claimed = faded + Claimed pill.
    /// Achievements show a medal disc with 3 tier stars instead of the square icon tile.
    public class GoalCard : MonoBehaviour
    {
        [Header("Frame")]
        public RectTransform body;
        public Image shadow, border, fill;
        public LayoutElement layout;

        [Header("Quest icon tile")]
        public GameObject questTile;
        public Image questGlyph;
        public CanvasGroup questTileGroup;

        [Header("Achievement medal")]
        public GameObject medal;
        public CanvasGroup medalGroup;
        public Image discShadow, discBorder, discFill, medalGlyph;
        public Image[] stars = new Image[3];

        [Header("Text")]
        public RectTransform textBlock;
        public CanvasGroup textGroup;
        public TMP_Text title, desc, count;
        public MetaProgressBar bar;

        [Header("Reward")]
        public RectTransform rewardColumn;
        public RewardChip chip;
        public PricePill pill;

        public GoalStatus status { get; private set; }
        public string Id { get; private set; }
        public RectTransform rt => (RectTransform)transform;

        const float QuestHeight = 80f, TallHeight = 101f;

        public void SetQuest(QuestView v)
        {
            Id = v.row.id;
            questTile.SetActive(true); medal.SetActive(false);
            questGlyph.sprite = MetaArt.Icon(v.row.icon);
            title.text = v.row.title;
            desc.gameObject.SetActive(false);
            Apply(v.Status, v.progress, v.row.target, v.row.Reward, v.Status == GoalStatus.InProgress ? QuestHeight : TallHeight);
            questTileGroup.alpha = v.Status == GoalStatus.Claimed ? 0.6f : 1f;
        }

        public void SetAchievement(AchievementView v)
        {
            Id = v.def.id;
            questTile.SetActive(false); medal.SetActive(true);
            medalGlyph.sprite = MetaArt.Icon(v.def.Icon);
            title.text = v.Title;
            desc.gameObject.SetActive(true);
            desc.text = v.row.desc;
            var s = v.Status;
            Apply(s, v.progress, v.row.target, v.row.Reward, TallHeight);
            bool gold = s != GoalStatus.InProgress;
            discFill.color = gold ? Palette.WarningBg : Palette.Locked;
            discBorder.color = gold ? MetaColors.Gold : Palette.Border;
            discShadow.color = gold ? MetaColors.GoldShadow : Palette.Shadow;
            medalGlyph.color = new Color(1, 1, 1, gold ? 1f : 0.55f);
            int filled = v.AllClaimed ? v.def.tiers.Count : v.row.tier;
            for (int i = 0; i < stars.Length; i++) stars[i].color = new Color(1, 1, 1, i < filled ? 1f : 0.25f);
            medalGroup.alpha = s == GoalStatus.Claimed ? 0.6f : 1f;
        }

        void Apply(GoalStatus s, int progress, int target, Reward reward, float height)
        {
            status = s;
            bool claimable = s == GoalStatus.Claimable, claimed = s == GoalStatus.Claimed;
            border.color = claimable ? Palette.Mint : Palette.Border;
            float bw = claimable ? 2.5f : 2f;
            fill.rectTransform.offsetMin = new Vector2(bw, bw); fill.rectTransform.offsetMax = new Vector2(-bw, -bw);
            shadow.gameObject.SetActive(claimable);
            shadow.color = MetaColors.MintCardShadow;
            count.text = $"{Mathf.Min(progress, target)}/{target}";
            bar.Set(target <= 0 ? 1f : progress / (float)target);
            textGroup.alpha = claimed ? 0.6f : 1f;
            chip.Set(reward);
            chip.Alpha = claimed ? 0.6f : 1f;
            pill.gameObject.SetActive(s != GoalStatus.InProgress);
            if (s != GoalStatus.InProgress) pill.Set(claimable ? PricePill.Kind.Claim : PricePill.Kind.Claimed);
            layout.preferredHeight = height;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
            Layout();
        }

        /// Reward column on the right (chip over pill, centred), text block between the icon and the column.
        void Layout()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(chip.rt);
            if (pill.gameObject.activeSelf) LayoutRebuilder.ForceRebuildLayoutImmediate(pill.rt);
            float colW = Mathf.Max(chip.rt.rect.width, pill.gameObject.activeSelf ? pill.rt.rect.width : 0f);
            float chipH = chip.rt.rect.height, pillH = pill.gameObject.activeSelf ? pill.rt.rect.height + 6f : 0f;
            float top = (chipH + pillH) / 2f;
            chip.rt.anchoredPosition = new Vector2(-colW / 2f, top - chipH / 2f);
            if (pill.gameObject.activeSelf) pill.rt.anchoredPosition = new Vector2(-colW / 2f, top - chipH - 6f - pill.rt.rect.height / 2f);
            float left = medal.activeSelf ? 80f : 76f;
            textBlock.offsetMin = new Vector2(left, textBlock.offsetMin.y);
            textBlock.offsetMax = new Vector2(-(12f + colW + 12f), textBlock.offsetMax.y);
            LayoutRebuilder.ForceRebuildLayoutImmediate(textBlock);
        }
    }
}
