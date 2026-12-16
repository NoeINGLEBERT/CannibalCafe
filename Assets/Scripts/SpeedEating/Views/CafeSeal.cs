using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Two hand-drawn arcs and glints, independent of resolution.
    internal sealed class CafeSeal : MaskableGraphic
    {
        float progress;
        internal void SetProgress(float t)
        {
            if (Mathf.Approximately(progress, t)) return;
            progress = t;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (progress <= 0) return;
            var gold = new Color32(237, 177, 139, 255);
            float sweep = Mathf.SmoothStep(0, 1, progress * 1.35f);
            for (int i = -1; i <= 1; i += 2)
            {
                Arc(mesh, 199, 2.8f, i, 1.38f, sweep, DinnerUI.Red);
                Arc(mesh, 213, 1.7f, i, 1.28f, sweep, gold);
                Star(mesh, new Vector2(0, i * 207), sweep * 26, gold);
                Star(mesh, new Vector2(0, i * 249), sweep * 6, DinnerUI.Red);
                float glint = Mathf.Sin(Mathf.PI * Mathf.Clamp01((progress - .38f) * 2));
                Star(mesh, new Vector2(i * 156, i * 145), glint * 22, DinnerUI.Cream);
            }
        }

        static void Arc(VertexHelper mesh, float r, float width, int side, float angle, float t, Color32 tint)
        {
            int start = mesh.currentVertCount;
            for (int i = 0; i <= 72; ++i)
            {
                float a = Mathf.Lerp(-angle, angle, i * t / 72);
                var normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * side;
                mesh.AddVert(normal * r, tint, Vector2.zero);
                mesh.AddVert(normal * (r + width), tint, Vector2.zero);
                int n = start + 2 * i;
                if (i == 0) continue;
                mesh.AddTriangle(n - 2, n - 1, n);
                mesh.AddTriangle(n - 1, n + 1, n);
            }
        }

        static void Star(VertexHelper mesh, Vector2 center, float size, Color32 tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            for (int i = 0; i < 8; ++i)
            {
                float a = i * Mathf.PI / 4;
                mesh.AddVert(center + new Vector2(.64f * Mathf.Cos(a), Mathf.Sin(a)) *
                    (size * (i % 2 == 0 ? 1 : .29f)), tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 8);
            }
        }
    }
}
