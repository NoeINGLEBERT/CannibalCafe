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
            float unit = rectTransform.lossyScale.x;
            float fringe = Mathf.Clamp(1 / Mathf.Max(.1f, unit), .5f, 4);
            for (int i = -1; i <= 1; i += 2)
            {
                Arc(mesh, 199, 2.8f, i, 1.38f, sweep, DinnerUI.Red, fringe);
                Arc(mesh, 213, 1.7f, i, 1.28f, sweep, gold, fringe);
                Star(mesh, new Vector2(0, i * 207), sweep * 26, gold);
                Star(mesh, new Vector2(0, i * 249), sweep * 6, DinnerUI.Red);
                float glint = Mathf.Sin(Mathf.PI * Mathf.Clamp01((progress - .38f) * 2));
                Star(mesh, new Vector2(i * 156, i * 145), glint * 22, DinnerUI.Cream);
            }
        }

        static void Arc(VertexHelper mesh, float r, float width, int side, float angle, float t, Color32 tint, float fringe)
        {
            int start = mesh.currentVertCount;
            // The smaller match seals can be thinner than one screen pixel.
            // Fade either edge over a pixel instead of cutting a jagged line.
            float center = r + .5f * width;
            float inner = Mathf.Max(.005f, (width - fringe) * .5f);
            float outer = (width + fringe) * .5f;
            var edge = tint;
            edge.a = 0;
            tint.a = (byte)(255 * Mathf.Min(1, width / fringe));
            for (int i = 0; i <= 72; ++i)
            {
                float a = Mathf.Lerp(-angle, angle, i * t / 72);
                var normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * side;
                mesh.AddVert(normal * (center - outer), edge, Vector2.zero);
                mesh.AddVert(normal * (center - inner), tint, Vector2.zero);
                mesh.AddVert(normal * (center + inner), tint, Vector2.zero);
                mesh.AddVert(normal * (center + outer), edge, Vector2.zero);
                if (i == 0) continue;
                for (int k = 0; k < 3; k++)
                {
                    int n = start + 4 * i + k;
                    mesh.AddTriangle(n - 4, n - 3, n);
                    mesh.AddTriangle(n - 3, n + 1, n);
                }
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
