using System;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Decorative board (Home hero, How-to-play demo). Pieces are laid out in the prefab; this keeps wires attached to their yarn.
    public class MiniBoard : MonoBehaviour
    {
        [Serializable] public struct Ball { public string id; public string color; public RectTransform rt; }
        [Serializable] public struct Link { public WireView view; public string a, b; }

        public Ball[] yarns = new Ball[0];
        public Link[] wires = new Link[0];

        public RectTransform root => (RectTransform)transform;

        public RectTransform Yarn(string id) { foreach (var y in yarns) if (y.id == id) return y.rt; return null; }
        public string ColorOf(string id) { foreach (var y in yarns) if (y.id == id) return y.color; return "Pink"; }
        public WireView Wire(string a, string b) { foreach (var w in wires) if ((w.a == a && w.b == b) || (w.a == b && w.b == a)) return w.view; return null; }

        public void Sync()
        {
            foreach (var w in wires)
            {
                var a = Yarn(w.a); var b = Yarn(w.b);
                if (a != null && b != null && w.view != null) w.view.SetEnds(a.anchoredPosition, b.anchoredPosition);
            }
        }
    }
}
