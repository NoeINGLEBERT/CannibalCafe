using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // One recycled incoming bubble. It only participates in the layout while visible.
    internal sealed class CafeTyping : MaskableGraphic
    {
        float started;

        protected override void OnEnable()
        {
            base.OnEnable();
            started = Time.unscaledTime;
        }

        void Update()
        {
            if (!CafeMotion.Reduced) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float t = Time.unscaledTime - started;
            for (int i = 0; i < 3; ++i)
            {
                float phase = (t - i * .14f) * 5.85f;
                float up = CafeMotion.Reduced ? .6f : Mathf.Pow(Mathf.Max(0, Mathf.Sin(phase)), 2);
                var center = new Vector2((i - 1) * 26, up * 11 - 4);
                var tint = DinnerUI.Ink;
                tint.a = .42f + .56f * up;
                int start = mesh.currentVertCount;
                mesh.AddVert(center, tint, Vector2.zero);
                for (int s = 0; s < 16; ++s)
                {
                    float a = s * Mathf.PI / 8;
                    mesh.AddVert(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (7 + 1.5f * up), tint, Vector2.zero);
                    mesh.AddTriangle(start, start + 1 + s, start + 1 + (s + 1) % 16);
                }
            }
        }
    }
}
