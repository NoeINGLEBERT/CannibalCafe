using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Keep the scene's Images, hit boxes, colour transitions and layout. Replace the
    // nine-slice mesh only for the café's plain round rectangles. One shared material
    // shades every size, including a one-pixel edge during a fractional scale tween.
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    internal sealed class CafeContour : BaseMeshEffect
    {
        [SerializeField] float radius, stroke;
        [SerializeField] bool leftTail, rightTail;
        float focus;

        internal float Radius => radius;
        internal float Focus
        {
            get => focus;
            set
            {
                if (Mathf.Approximately(value, focus)) return;
                focus = value;
                graphic.SetVerticesDirty();
            }
        }

        internal static void Bind(Transform root)
        {
            var lobby = root.GetComponentInParent<CafeLobby>(true);
            if (!lobby || !lobby.Surface) return;
            foreach (var image in root.GetComponentsInChildren<Image>(true))
                Attach(image, lobby.Surface);
        }

        internal static CafeContour Attach(Image image, Material material)
        {
            if (image.TryGetComponent(out CafeContour existing)) return existing;
            if (!material || image.type != Image.Type.Sliced || !image.sprite ||
                image.pixelsPerUnitMultiplier >= 100 || image.GetComponent<Mask>()) return null;
            var sprite = image.sprite;
            float units = image.pixelsPerUnitMultiplier;
            float width;
            switch (sprite.name)
            {
                case "SlicedSprite":
                case "SlicedSpriteMessageIn":
                case "SlicedSpriteMessageOut":
                    width = 0;
                    break;
                case "SlicedSpriteEmptyThin": width = 16 / units; break;
                case "SlicedSpriteEmptyThick": width = 128 / units; break;
                default: return null;
            }
            var contour = image.gameObject.AddComponent<CafeContour>();
            contour.radius = sprite.border.x / units;
            contour.stroke = width;
            contour.leftTail = sprite.name == "SlicedSpriteMessageIn";
            contour.rightTail = sprite.name == "SlicedSpriteMessageOut";
            image.material = material;
            return contour;
        }

        internal void Outline(Material material, float corner)
        {
            graphic.material = material;
            radius = corner;
            stroke = 3.2f;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            Rect rect = graphic.rectTransform.rect;
            mesh.Clear();
            if (rect.width <= 0 || rect.height <= 0) return;

            var size = rect.size * .5f;
            float corner = Mathf.Min(radius, Mathf.Min(size.x, size.y));
            // The signs select the square bottom corner on sent and received
            // messages. A negative stroke is reserved for the animated field.
            var shape = new Vector4(leftTail ? -size.x : size.x, rightTail ? -size.y : size.y,
                corner, focus > 0 ? -focus : stroke);
            // Allow coverage outside the mathematical edge. This does not affect
            // ScrollRect layout, keyboard focus or the original raycast bounds.
            size += Vector2.one * (focus > 0 ? 14 : 3);
            Draw(mesh, rect.center, size, shape, graphic.color);
        }

        internal static void Draw(VertexHelper mesh, Vector2 center, Vector2 size, Vector4 shape, Color32 color)
        {
            int start = mesh.currentVertCount;
            var vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.uv1 = shape;
            for (int i = 0; i < 4; ++i)
            {
                var point = new Vector2(i < 2 ? -size.x : size.x, i == 0 || i == 3 ? -size.y : size.y);
                vertex.position = center + point;
                vertex.uv0 = point;
                mesh.AddVert(vertex);
            }
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
