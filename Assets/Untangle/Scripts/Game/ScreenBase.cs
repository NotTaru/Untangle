using UnityEngine;

namespace Untangle.Game
{
    /// A full-screen page under App.Column (Home, Level Select, How to play, Gameplay). Each one is a prefab:
    /// layout lives in the prefab, the subclass only wires buttons in Init and drives state.
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class ScreenBase : MonoBehaviour
    {
        protected App app;
        CanvasGroup cg;
        public RectTransform root => (RectTransform)transform;
        public CanvasGroup group => cg ? cg : (cg = GetComponent<CanvasGroup>());
        public virtual void Init(App a) { app = a; }
        public virtual void OnShow() { }
        public virtual void OnHide() { }
        public virtual bool OnBack() => false;   // Android back button; return true when handled
    }
}
