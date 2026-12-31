using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.UI
{
    // Makes a menu's surface liquid glass (CardboardXR/Glass), as dark as M3Backdrop has it, and has it open with a little spring. For the menus an open palm brings up;
    // apps' windows stay plain, since they're looked at for longer and there may be several.
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public class M3Glass : BaseMeshEffect
    {
        static Material s_Material;

        [SerializeField] float m_Radius = M3Theme.k_ShapePanel;

        public void SetRadius(float radius)
        {
            m_Radius = radius;
            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        // On a surface, which keeps its color and shape.
        public static M3Glass On(RectTransform surface, float radius)
        {
            var glass = surface.gameObject.AddComponent<M3Glass>();
            glass.SetRadius(radius);
            return glass;
        }

        static Material Shared
        {
            get
            {
                if (s_Material == null && Resources.Load<Shader>("Glass") is { } shader)
                    s_Material = new Material(shader) { name = "Glass", hideFlags = HideFlags.HideAndDontSave };
                return s_Material;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            // It stays the plain surface without its shader.
            if (Shared != null)
                graphic.material = Shared;
            if (TryGetComponent<M3Fade>(out var fade))
                fade.Springs = true;
            AskForChannels();
        }

        protected override void OnDisable()
        {
            if (graphic != null)
                graphic.material = null;
            base.OnDisable();
        }

        protected override void OnTransformParentChanged() => AskForChannels();

        void AskForChannels()
        {
            var canvas = GetComponentInParent<Canvas>(true);
            if (canvas != null)
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || Shared == null)
                return;
            // One rectangle: the shader makes the round corners.
            var rect = graphic.rectTransform.rect;
            var half = rect.size / 2f;
            var radius = Mathf.Min(m_Radius, Mathf.Min(half.x, half.y));
            Color32 color = graphic.color;
            mesh.Clear();
            for (var i = 0; i < 4; i++)
            {
                var at = new Vector2(i is 0 or 1 ? -half.x : half.x, i is 0 or 3 ? -half.y : half.y);
                mesh.AddVert(new UIVertex
                {
                    position = at + rect.center,
                    color = color,
                    uv0 = new Vector4(0.5f, 0.5f),
                    uv1 = new Vector4(at.x, at.y, half.x, half.y),
                    uv2 = new Vector4(radius, color.a / 255f),
                });
            }
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }
    }
}
