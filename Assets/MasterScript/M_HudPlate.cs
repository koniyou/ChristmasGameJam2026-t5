using UnityEngine;
using UnityEngine.UI;

namespace MasterRelay
{
    // ボタンの丸枠と単語欄を同じ縁取りで描く。外部フォントの丸囲み文字に依存しない。
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class M_HudPlate : MaskableGraphic
    {
        private float radius, border;
        private Color rim;

        public void Setup(Color fill, Color edge, float corner, float thickness)
        {
            raycastTarget = false;
            color = fill;
            rim = edge;
            radius = corner;
            border = thickness;
            SetVerticesDirty();
        }

        public void SetRim(Color edge)
        {
            if (rim == edge) return;
            rim = edge;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            if (r.width < 2 || r.height < 2) return;
            float round = Mathf.Min(radius, .5f * Mathf.Min(r.width, r.height));
            var clear = new Color(rim.r, rim.g, rim.b, 0f);
            mesh.AddVert(r.center, color, Vector2.zero);
            const int steps = 12, total = (steps + 1) * 4;
            for (int i = 0; i < total; ++i)
            {
                int corner = i / (steps + 1);
                float angle = (corner + (i % (steps + 1)) / (float)steps) * Mathf.PI * .5f;
                Vector2 unit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 pivot = new Vector2(corner == 0 || corner == 3 ? r.xMax - round : r.xMin + round,
                    corner < 2 ? r.yMax - round : r.yMin + round);
                mesh.AddVert(pivot + unit * (round - border - .5f), color, Vector2.zero);
                mesh.AddVert(pivot + unit * (round - border + .5f), rim, Vector2.zero);
                mesh.AddVert(pivot + unit * (round - .5f), rim, Vector2.zero);
                mesh.AddVert(pivot + unit * (round + .5f), clear, Vector2.zero);
            }
            for (int i = 0; i < total; ++i)
            {
                int a = 1 + 4 * i, b = 1 + 4 * ((i + 1) % total);
                mesh.AddTriangle(0, b, a);
                for (int k = 0; k < 3; k++, a++, b++)
                {
                    mesh.AddTriangle(a, b, a+1);
                    mesh.AddTriangle(a+1, b, b+1);
                }
            }
        }
    }
}
