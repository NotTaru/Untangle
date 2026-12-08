using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Dashed rounded-rectangle stroke (Figma "Stitch": 2px dashed border inside the board cards).
    [RequireComponent(typeof(CanvasRenderer))]
    public class DashedOutline : MaskableGraphic
    {
        public float radius = 24f, thickness = 2f, dash = 6f, gap = 5f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float h = thickness / 2f;
            float x0 = r.xMin + h, x1 = r.xMax - h, y0 = r.yMin + h, y1 = r.yMax - h;
            float rad = Mathf.Max(0, Mathf.Min(radius - h, (x1 - x0) / 2f, (y1 - y0) / 2f));
            var pts = new List<Vector2>();
            void Arc(float cx, float cy, float a0)
            {
                for (int i = 0; i <= 12; i++)
                {
                    float a = (a0 + 90f * i / 12f) * Mathf.Deg2Rad;
                    pts.Add(new Vector2(cx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad));
                }
            }
            Arc(x0 + rad, y1 - rad, 90); Arc(x0 + rad, y0 + rad, 180); Arc(x1 - rad, y0 + rad, 270); Arc(x1 - rad, y1 - rad, 0);
            pts.Add(pts[0]);
            float period = Mathf.Max(0.5f, dash + gap), s = 0;
            if (dash <= 0.01f) return;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 p = pts[i], q = pts[i + 1];
                float len = Vector2.Distance(p, q);
                if (len < 1e-4f) continue;
                Vector2 dir = (q - p) / len, n = new Vector2(-dir.y, dir.x) * h;
                // explicit progress + guard: a float-rounding zero step must never stall this loop
                float t = 0; int guard = 0;
                while (t < len - 1e-4f && guard++ < 512)
                {
                    float phase = Mathf.Repeat(s + t, period);
                    if (phase < dash - 1e-4f)
                    {
                        float end = Mathf.Min(len, t + (dash - phase));
                        Quad(vh, p + dir * t, p + dir * end, n);
                        t = end;
                    }
                    else t = Mathf.Min(len, t + Mathf.Max(period - phase, 1e-3f));
                }
                s += len;
            }
        }

        void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 n)
        {
            int i = vh.currentVertCount;
            var v = UIVertex.simpleVert; v.color = color;
            v.position = a + n; vh.AddVert(v); v.position = a - n; vh.AddVert(v);
            v.position = b - n; vh.AddVert(v); v.position = b + n; vh.AddVert(v);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
