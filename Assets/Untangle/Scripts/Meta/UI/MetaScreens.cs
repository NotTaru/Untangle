using Untangle.Game;
using UnityEngine;

namespace Untangle.Meta
{
    /// Registers the meta screens with the app. Placed on "Untangle App" in Main.unity, with the three screen prefabs
    /// under Canvas/SafeArea/Column next to the game screens (inactive). App doesn't know them: this component inits
    /// them after App.Awake, and opens them with App.Show like any other screen.
    [DefaultExecutionOrder(-100)]   // before App.Awake shows Home, so the rail knows the screens are ready
    public class MetaScreens : MonoBehaviour
    {
        public enum Kind { Shop, Quests, Awards }

        [SerializeField] ShopScreen shop;
        [SerializeField] QuestsScreen quests;
        [SerializeField] AwardsScreen awards;

        static MetaScreens instance;
        public static bool Ready => instance != null && instance.ready;
        bool ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Awake()
        {
            instance = this;
            var app = GetComponentInParent<App>() ?? App.I;
            if (app == null || !MetaService.Available) { Debug.LogWarning("[Untangle] Meta screens are off"); return; }
            foreach (ScreenBase s in new ScreenBase[] { shop, quests, awards })
            {
                if (s == null) continue;
                try { s.Init(app); }
                catch (System.Exception e) { Debug.LogException(e); continue; }
                s.gameObject.SetActive(false);
            }
            ready = shop != null && quests != null && awards != null;
        }

        void OnDestroy() { if (instance == this) instance = null; }

        public static void Open(Kind k)
        {
            if (!Ready || App.I == null) { App.I?.Toast("Not available right now"); return; }
            ScreenBase s = k == Kind.Shop ? instance.shop : k == Kind.Quests ? (ScreenBase)instance.quests : instance.awards;
            App.I.Show(s, Transition.PushLeft);
        }
    }
}
