using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // A stencil alone can only include or exclude a pixel. Supply the same
    // continuous circle coordinates to each layer of the two small portraits.
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    internal sealed class CafeThumbnail : BaseMeshEffect
    {
        RectTransform frame;

        internal static void Bind(PortraitRenderer portrait)
        {
            var lobby = portrait.GetComponentInParent<CafeLobby>(true);
            if (!lobby || !lobby.Thumbnail || !portrait.TryGetComponent<Mask>(out var stencil)) return;
            var root = (RectTransform)portrait.transform;
            stencil.enabled = false;
            portrait.GetComponent<Image>().enabled = false;
            foreach (var layer in portrait.GetComponentsInChildren<Image>(true))
            {
                if (layer.transform == root) continue;
                if (!layer.TryGetComponent<CafeThumbnail>(out var effect))
                    effect = layer.gameObject.AddComponent<CafeThumbnail>();
                effect.frame = root;
                layer.material = lobby.Thumbnail;
            }
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !frame) return;
            Rect bounds = frame.rect;
            if (bounds.width <= 0 || bounds.height <= 0) return;
            var local = frame.worldToLocalMatrix * transform.localToWorldMatrix;
            UIVertex vertex = default;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                Vector2 point = (Vector2)local.MultiplyPoint3x4(vertex.position) - bounds.center;
                vertex.uv1 = new Vector2(2 * point.x / bounds.width, 2 * point.y / bounds.height);
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
