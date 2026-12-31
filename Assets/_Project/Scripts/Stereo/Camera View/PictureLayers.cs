using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CardboardXR.Stereo
{
    // What the camera's picture needs to be drawn in layers at its measured depth (CardboardXR/Passthrough), so that each eye sees past the edges
    // of near things: which side of every step from near to far each place is on, as finely as the picture has it, and the room behind near things. Made once for
    // every image, for both eyes. Works on the GPU (CardboardXR/PassthroughFill).
    public sealed class PictureLayers : IDisposable
    {
        // The shader's names for the layers; the screen itself has all of the picture.
        public const int k_Farther = 1;
        public const int k_Behind = 2;
        const int k_ShrinkPass = 0;
        const int k_SpreadPass = 1;
        const int k_ReachPass = 5;
        const int k_OutlinePass = 6;
        const int k_NearPass = 7;
        // The room behind near things, in pixels. It's blurred, so it needs no more.
        const int k_FillWidth = 192;
        const int k_FillHeight = 144;
        // The outlines, about as fine as an eye's picture has them.
        public const int k_OutlineWidth = 1024;
        static readonly int k_CameraImageId = Shader.PropertyToID("_CameraImage");
        static readonly int k_DepthMapId = Shader.PropertyToID("_DepthMap");
        static readonly int k_DepthTransformId = Shader.PropertyToID("_DepthTransform");
        static readonly int k_SmallId = Shader.PropertyToID("_Small");
        static readonly int k_SmallSizeId = Shader.PropertyToID("_SmallSize");
        static readonly int k_UnknownId = Shader.PropertyToID("_Unknown");
        static readonly int k_FillMapId = Shader.PropertyToID("_FillMap");
        static readonly int k_ReachId = Shader.PropertyToID("_Reach");
        static readonly int k_NearMapId = Shader.PropertyToID("_NearMap");
        static readonly int k_OutlineId = Shader.PropertyToID("_Outline");

        // Its own copy: DepthSteady uses settings of the same names.
        readonly Material m_Material;
        // One over the depth and how steep it is, for the two after it.
        RenderTexture m_Near;
        RenderTexture m_Reach;
        readonly RenderTexture m_Outline;
        CommandBuffer m_Commands;

        // The image, small, with one over its depth in alpha; and the room behind near things, alike.
        public RenderTexture Small { get; }
        public RenderTexture Fill { get; }
        public int OutlineWidth => m_Outline.width;

        // material: of the shader CardboardXR/PassthroughFill.
        public PictureLayers(Material material, int outline = k_OutlineWidth)
        {
            m_Material = new Material(material) { hideFlags = HideFlags.HideAndDontSave };
            Small = Make("Picture Small", k_FillWidth, k_FillHeight);
            Fill = Make("Picture Behind", k_FillWidth, k_FillHeight);
            m_Outline = Make("Picture Outline", outline, outline * 3 / 4);
        }

        // Takes an image and its depth, by the image's own coordinates. unknown: one over the depth where there's none.
        public void Add(Texture image, Texture depth, float unknown)
        {
            if (m_Reach == null || m_Reach.width != depth.width || m_Reach.height != depth.height)
            {
                Release(m_Reach);
                Release(m_Near);
                m_Near = Make("Picture Near", depth.width, depth.height);
                m_Reach = Make("Picture Reach", depth.width, depth.height);
            }
            m_Material.SetTexture(k_CameraImageId, image);
            m_Material.SetTexture(k_DepthMapId, depth);
            m_Material.SetMatrix(k_DepthTransformId, Matrix4x4.identity);
            m_Material.SetVector(k_SmallSizeId, new Vector4(1f / k_FillWidth, 1f / k_FillHeight, k_FillWidth, k_FillHeight));
            m_Material.SetFloat(k_UnknownId, unknown);
            m_Material.SetTexture(k_SmallId, Small);
            m_Material.SetTexture(k_NearMapId, m_Near);
            m_Material.SetTexture(k_ReachId, m_Reach);
            m_Commands ??= new CommandBuffer { name = "Picture Layers" };
            m_Commands.Clear();
            Draw(Small, k_ShrinkPass);
            Draw(Fill, k_SpreadPass);
            Draw(m_Near, k_NearPass);
            Draw(m_Reach, k_ReachPass);
            Draw(m_Outline, k_OutlinePass);
            Graphics.ExecuteCommandBuffer(m_Commands);
        }

        void Draw(RenderTexture target, int pass)
        {
            m_Commands.SetRenderTarget(target, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            m_Commands.DrawProcedural(Matrix4x4.identity, m_Material, pass, MeshTopology.Triangles, 3);
        }

        // Has a layer's material use what the last image gave.
        public void Show(Material layer)
        {
            layer.SetTexture(k_SmallId, Small);
            layer.SetTexture(k_FillMapId, Fill);
            layer.SetTexture(k_ReachId, m_Reach);
            layer.SetTexture(k_OutlineId, m_Outline);
        }

        static RenderTexture Make(string name, int width, int height) => new(width, height, 0, RenderTextureFormat.ARGBHalf)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
        };

        static void Release(Object made)
        {
            if (made == null)
                return;
            if (made is RenderTexture texture)
                texture.Release();
            if (Application.isPlaying)
                Object.Destroy(made);
            else
                Object.DestroyImmediate(made);
        }

        public void Dispose()
        {
            foreach (var made in new Object[] { Small, Fill, m_Near, m_Reach, m_Outline, m_Material })
                Release(made);
            m_Commands?.Release();
            m_Commands = null;
        }
    }
}
