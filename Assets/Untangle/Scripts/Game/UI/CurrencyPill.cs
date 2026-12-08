using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Coin Pill (no +) and Diamond Pill (with + that opens Get diamonds).
    public class CurrencyPill : MonoBehaviour
    {
        public bool diamond;
        [SerializeField] TMP_Text label;
        [SerializeField] RectTransform icon;
        [SerializeField] Button plus;
        int shown = -1;
        bool wired;

        public Vector3 IconPos => icon.position;

        static readonly System.Collections.Generic.List<CurrencyPill> shownPills = new System.Collections.Generic.List<CurrencyPill>();

        /// The coin (or diamond) pill on the screen in front: the last one enabled. Sheets fly rewards to it.
        public static CurrencyPill Showing(bool diamond)
        {
            for (int i = shownPills.Count - 1; i >= 0; i--)
            {
                var p = shownPills[i];
                if (p != null && p.diamond == diamond && p.isActiveAndEnabled) return p;
            }
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => shownPills.Clear();

        void Awake()
        {
            if (wired) return;
            wired = true;
            if (plus != null) UI.Bind(plus, () => Shop.OpenDiamonds(null));
            Save.Changed += OnChanged;
        }

        void OnEnable() { Awake(); Refresh(false); shownPills.Remove(this); shownPills.Add(this); }
        void OnDisable() => shownPills.Remove(this);
        void OnDestroy() { Save.Changed -= OnChanged; shownPills.Remove(this); }
        void OnChanged() { if (holds == 0) Refresh(false); }

        int holds;
        /// Keeps showing the old number while a reward is flying in (meta reward flights). Release shows the new one.
        public void Hold() => holds++;
        public void Release()
        {
            holds = Mathf.Max(0, holds - 1);
            if (holds > 0) return;
            Refresh(false);
            Tw.Pop(transform, 1.14f, 0.3f);
        }

        public void Refresh(bool animate)
        {
            int v = diamond ? Save.Data.diamonds : Save.Data.coins;
            if (v == shown) return;
            label.text = v.ToString("#,0");
            shown = v;
        }

        public void Bump() { Refresh(false); Tw.Pop(transform, 1.12f, 0.3f); }
    }
}
