using UnityEngine;

namespace Untangle.Game
{
    /// Base for the content of one sheet prefab (a variant of Sheet Frame with its own layout under Panel).
    [RequireComponent(typeof(SheetView))]
    public abstract class SheetContent : MonoBehaviour
    {
        SheetView sheet;
        protected App app;
        public SheetView Sheet => sheet ? sheet : (sheet = GetComponent<SheetView>());
        public RectTransform Panel => Sheet.Panel;
        /// Wire buttons here; called once, right after the prefab is instantiated.
        public virtual void OnOpen(App a) { app = a; }
        public void Close() => Sheet.Close();
    }
}
