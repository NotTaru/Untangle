using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Sound / Music / Vibration toggle used by the Pause and Settings sheets.
    public class SettingsToggle : MonoBehaviour
    {
        public enum Setting { Sound, Music, Vibration }
        public Setting setting;
        [SerializeField] Button button;
        [SerializeField] TMP_Text label;
        [SerializeField] Image track;
        [SerializeField] RectTransform knob;

        bool Get() => setting == Setting.Sound ? Save.Data.sound : setting == Setting.Music ? Save.Data.music : Save.Data.vibration;
        void Put(bool v) { if (setting == Setting.Sound) Save.Data.sound = v; else if (setting == Setting.Music) Save.Data.music = v; else Save.Data.vibration = v; }

        void Awake()
        {
            Apply(Get(), false);
            // not UI.Bind: the tap plays after the flip, so turning Sound on is heard and turning it off is silent
            button.onClick.AddListener(() =>
            {
                bool v = !Get(); Put(v); Save.Commit(); Apply(v, true);
                Feedback.Tap();
                if (setting == Setting.Music) Feedback.RefreshMusic();
            });
        }

        void Apply(bool on, bool anim)
        {
            // A19: knob slides 14px in 150ms, track fades to mint
            var to = new Vector2(on ? 7 : -7, 0);
            if (anim) { Tw.Anchor(knob, to, 0.15f).SetEase(Ease.OutCubic); Tw.Tint(track, on ? Palette.Mint : Palette.Border, 0.15f); }
            else { knob.anchoredPosition = to; track.color = on ? Palette.Mint : Palette.Border; }
        }
    }
}
