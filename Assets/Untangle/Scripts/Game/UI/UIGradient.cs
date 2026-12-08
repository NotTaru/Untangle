using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Three-stop vertical gradient for a sprite-less Image (Figma: screen background, Level Select bottom fade).
    [RequireComponent(typeof(Graphic))]
    public class UIGradient : BaseMeshEffect
    {
        public Color top = Palette.GradientTop;
        public Color middle = Palette.Cream;
        [Range(0, 1)] public float middleAt = 0.55f;
        public Color bottom = Palette.Cream;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            var r = graphic.rectTransform.rect;
            Color tint = graphic.color;
            float yMid = r.yMax - r.height * middleAt;
            vh.Clear();
            void V(float x, float y, Color c) { var v = UIVertex.simpleVert; v.position = new Vector3(x, y); v.color = c * tint; vh.AddVert(v); }
            V(r.xMin, r.yMax, top); V(r.xMax, r.yMax, top);
            V(r.xMax, yMid, middle); V(r.xMin, yMid, middle);
            V(r.xMin, r.yMin, bottom); V(r.xMax, r.yMin, bottom);
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
            vh.AddTriangle(3, 2, 5); vh.AddTriangle(5, 4, 3);
        }
    }
}
